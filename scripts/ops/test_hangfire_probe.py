"""Tests de la sonde /health (#505). Lancer : python3 -m unittest discover -s scripts/ops"""
import http.server
import json
import tempfile
import threading
import unittest
from pathlib import Path

import hangfire_probe as p

NOW = 1_800_000_000
STEP = 300  # 5 min


def series(results, now=NOW):
    """results : liste du plus ancien au plus récent, un échantillon toutes les 5 min, le dernier = now."""
    n = len(results)
    return [{"ts": now - (n - 1 - i) * STEP, "result": r, "code": None} for i, r in enumerate(results)]


def ev(results, previous=p.STATE_OK, config=p.Config()):
    return p.evaluate(series(results), previous, NOW, config)


class EvaluateTests(unittest.TestCase):
    def test_healthy(self):
        self.assertEqual(ev([p.OK] * 12), p.STATE_OK)

    def test_continuous_failure(self):
        self.assertEqual(ev([p.FAIL] * 12), p.STATE_INCIDENT)

    def test_api_unreachable_with_working_network_is_a_failure(self):
        # probe() rend FAIL quand l'API ne répond pas mais que le contrôle Internet répond
        self.assertEqual(ev([p.OK] * 3 + [p.FAIL] * 9), p.STATE_INCIDENT)

    def test_oscillating_two_ok_one_fail_no_incident(self):
        self.assertEqual(ev([p.OK, p.OK, p.FAIL] * 4), p.STATE_OK)

    def test_oscillating_two_fail_one_ok_incident(self):
        # le cas de #504 : redémarrages réguliers, /health sain juste après chacun
        self.assertEqual(ev([p.FAIL, p.FAIL, p.OK] * 4), p.STATE_INCIDENT)

    def test_exactly_half_is_not_more_than_half(self):
        self.assertEqual(ev([p.OK, p.FAIL] * 6), p.STATE_OK)

    def test_too_few_samples_no_incident(self):
        self.assertEqual(ev([p.FAIL] * 5), p.STATE_OK)
        self.assertEqual(ev([p.FAIL] * 6), p.STATE_INCIDENT)

    def test_old_failures_outside_window_ignored(self):
        old = series([p.FAIL] * 20, now=NOW - 2 * 3600)
        recent = series([p.OK] * 12)
        self.assertEqual(p.evaluate(old + recent, p.STATE_OK, NOW), p.STATE_OK)

    def test_vm_offline_is_ignored(self):
        # la VM est hors ligne : 12 échantillons inconnus, aucune fausse alerte
        self.assertEqual(ev([p.UNKNOWN] * 12), p.STATE_OK)
        # et un incident en cours n'est pas levé par des inconnus
        self.assertEqual(ev([p.UNKNOWN] * 12, previous=p.STATE_INCIDENT), p.STATE_INCIDENT)

    def test_unknown_samples_do_not_count_toward_the_majority(self):
        self.assertEqual(ev([p.UNKNOWN] * 8 + [p.FAIL] * 4), p.STATE_OK)  # 4 connus < 6
        self.assertEqual(ev([p.UNKNOWN] * 6 + [p.FAIL] * 6), p.STATE_INCIDENT)

    def test_recovery_needs_a_clean_half_hour(self):
        # incident en cours, 3 sains seulement (15 min) : on garde l'incident
        self.assertEqual(ev([p.FAIL] * 9 + [p.OK] * 3, previous=p.STATE_INCIDENT), p.STATE_INCIDENT)
        # 7 sains (30 min : 7 échantillons à 0,5,...,30 min), plus aucun échec dans la fenêtre
        self.assertEqual(ev([p.FAIL] * 5 + [p.OK] * 7, previous=p.STATE_INCIDENT), p.STATE_OK)

    def test_recovery_blocked_by_one_recent_failure(self):
        self.assertEqual(ev([p.OK] * 10 + [p.FAIL, p.OK], previous=p.STATE_INCIDENT), p.STATE_INCIDENT)

    def test_recovery_needs_minimum_samples(self):
        self.assertEqual(ev([p.OK, p.OK], previous=p.STATE_INCIDENT), p.STATE_INCIDENT)

    def test_oscillation_does_not_flip_back_to_ok_after_each_restart(self):
        pattern = [p.FAIL, p.FAIL, p.OK] * 4
        self.assertEqual(ev(pattern, previous=p.STATE_INCIDENT), p.STATE_INCIDENT)

    def test_config_from_env(self):
        c = p.config_from_env({"HF_PROBE_WINDOW_MIN": "5", "HF_PROBE_MIN_SAMPLES": "2",
                               "HF_PROBE_RECOVERY_MIN": "2", "HF_PROBE_RECOVERY_SAMPLES": "1"})
        self.assertEqual((c.window_s, c.min_samples, c.recovery_s, c.recovery_min_samples), (300, 2, 120, 1))
        self.assertEqual(p.config_from_env({}), p.Config())


class _Handler(http.server.BaseHTTPRequestHandler):
    mode = "healthy"

    def _reply(self):
        if self.path == "/control":
            code, body = 200, b""
        elif _Handler.mode == "healthy":
            code, body = 200, b"Healthy"
        elif _Handler.mode == "wrong-body":
            code, body = 200, b"Degraded"
        else:
            code, body = 503, b"Unhealthy"
        self.send_response(code)
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        if self.command != "HEAD":
            self.wfile.write(body)

    do_GET = do_HEAD = _reply

    def log_message(self, format, *args):
        pass


class ProbeAndRunTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.server = http.server.HTTPServer(("127.0.0.1", 0), _Handler)
        cls.base = f"http://127.0.0.1:{cls.server.server_port}"
        threading.Thread(target=cls.server.serve_forever, daemon=True).start()

    @classmethod
    def tearDownClass(cls):
        cls.server.shutdown()

    def test_probe_results(self):
        _Handler.mode = "healthy"
        self.assertEqual(p.probe(self.base + "/health", self.base + "/control"), (p.OK, 200))
        _Handler.mode = "wrong-body"
        self.assertEqual(p.probe(self.base + "/health", self.base + "/control"), (p.FAIL, 200))
        _Handler.mode = "unhealthy"
        self.assertEqual(p.probe(self.base + "/health", self.base + "/control"), (p.FAIL, 503))

    def test_unreachable_api_with_working_control_is_fail(self):
        # port fermé pour l'API, contrôle joignable
        self.assertEqual(p.probe("http://127.0.0.1:1/health", self.base + "/control"), (p.FAIL, None))

    def test_unreachable_api_and_control_is_unknown(self):
        self.assertEqual(p.probe("http://127.0.0.1:1/health", "http://127.0.0.1:1/"), (p.UNKNOWN, None))

    def test_run_end_to_end_incident_then_recovery(self):
        _Handler.mode = "unhealthy"
        with tempfile.TemporaryDirectory() as d:
            env = {"HF_PROBE_STATE_DIR": d, "HF_PROBE_URL": self.base + "/health",
                   "HF_PROBE_CONTROL_URL": self.base + "/control",
                   "HF_PROBE_WINDOW_MIN": "60", "HF_PROBE_MIN_SAMPLES": "3",
                   "HF_PROBE_RECOVERY_MIN": "10", "HF_PROBE_RECOVERY_SAMPLES": "2"}
            states = [p.run(env, now=NOW + i * STEP) for i in range(3)]
            self.assertEqual(states, [p.STATE_OK, p.STATE_OK, p.STATE_INCIDENT])
            saved = json.loads((Path(d) / "health-probe.state").read_text())
            self.assertEqual(saved, {"state": "INCIDENT", "since": NOW})  # premier échec de la fenêtre

            _Handler.mode = "healthy"
            states = [p.run(env, now=NOW + (3 + i) * STEP) for i in range(3)]
            self.assertEqual(states, [p.STATE_INCIDENT, p.STATE_INCIDENT, p.STATE_OK])
            self.assertEqual(len((Path(d) / "health-probe.jsonl").read_text().splitlines()), 6)
            saved = json.loads((Path(d) / "health-probe.state").read_text())
            self.assertEqual(saved["state"], "OK")
            self.assertEqual(saved["last_incident"], {"start": NOW, "end": saved["since"]})

    def test_run_prunes_and_tolerates_corrupt_files(self):
        _Handler.mode = "healthy"
        with tempfile.TemporaryDirectory() as d:
            (Path(d) / "health-probe.jsonl").write_text(
                'not json\n{"ts": %d, "result": "fail", "code": 503}\n' % (NOW - 3 * 3600))
            (Path(d) / "health-probe.state").write_text("garbage")
            env = {"HF_PROBE_STATE_DIR": d, "HF_PROBE_URL": self.base + "/health",
                   "HF_PROBE_CONTROL_URL": self.base + "/control"}
            self.assertEqual(p.run(env, now=NOW), p.STATE_OK)
            self.assertEqual(len((Path(d) / "health-probe.jsonl").read_text().splitlines()), 1)


class MainTests(unittest.TestCase):
    def test_crash_exits_nonzero_without_stdout(self):
        import contextlib
        import io
        out, err = io.StringIO(), io.StringIO()
        real_run = p.run
        p.run = lambda *a, **k: (_ for _ in ()).throw(OSError("disk full"))
        try:
            with contextlib.redirect_stdout(out), contextlib.redirect_stderr(err):
                code = p.main()
        finally:
            p.run = real_run
        self.assertEqual(code, 1)
        self.assertEqual(out.getvalue(), "")
        self.assertIn("disk full", err.getvalue())


class _FakeResponse:
    def __init__(self, status=200):
        self.status = status

    def read(self, n=-1):
        return b"OK"

    def __enter__(self):
        return self

    def __exit__(self, *a):
        return False


class HeartbeatTests(unittest.TestCase):
    """Battement de cœur (#592) : urlopen est remplacé, aucun réseau."""

    URL = "https://hc-ping.com/00000000-0000-0000-0000-000000000000"

    def setUp(self):
        self.calls = []
        self.fail_with = None
        self.tmp = tempfile.TemporaryDirectory()
        self.home = Path(self.tmp.name)
        self.addCleanup(self.tmp.cleanup)
        self.real = (p.urllib.request.urlopen, p.run, p.heartbeat_url)
        self.addCleanup(self._restore)
        p.urllib.request.urlopen = self._urlopen
        p.heartbeat_url = lambda env=None, home=None: self.url

    def _restore(self):
        p.urllib.request.urlopen, p.run, p.heartbeat_url = self.real

    url = URL

    def _urlopen(self, req, timeout=None):
        self.calls.append((req.full_url, timeout))
        if self.fail_with is not None:
            raise self.fail_with
        return _FakeResponse()

    def _main(self, state=p.STATE_OK):
        import contextlib
        import io
        out, err = io.StringIO(), io.StringIO()
        p.run = lambda *a, **k: state
        with contextlib.redirect_stdout(out), contextlib.redirect_stderr(err):
            code = p.main()
        return code, out.getvalue(), err.getvalue()

    def write_file(self, text):
        f = self.home / p.HEARTBEAT_FILE
        f.parent.mkdir(parents=True)
        f.write_text(text, encoding="utf-8")

    # --- résolution de l'URL (la vraie fonction)
    def test_no_url_configured(self):
        self.assertIsNone(self.real[2]({}, home=self.home))

    def test_url_from_env(self):
        self.assertEqual(self.real[2]({"HF_PROBE_HEARTBEAT_URL": " " + self.URL + " "}, home=self.home), self.URL)

    def test_url_from_file_first_line(self):
        self.write_file(self.URL + "\nignored\n")
        self.assertEqual(self.real[2]({}, home=self.home), self.URL)

    def test_env_wins_over_file(self):
        self.write_file("https://file.example/ping\n")
        self.assertEqual(self.real[2]({"HF_PROBE_HEARTBEAT_URL": self.URL}, home=self.home), self.URL)

    def test_empty_env_disables_even_with_file(self):
        self.write_file(self.URL + "\n")
        self.assertIsNone(self.real[2]({"HF_PROBE_HEARTBEAT_URL": ""}, home=self.home))

    def test_empty_file_is_no_url(self):
        self.write_file("")
        self.assertIsNone(self.real[2]({}, home=self.home))

    # --- main()
    def test_no_url_no_network_call(self):
        self.url = None
        code, out, err = self._main()
        self.assertEqual((code, out, err, self.calls), (0, "STATE=OK\n", "", []))

    def test_ping_when_ok(self):
        code, out, _ = self._main(p.STATE_OK)
        self.assertEqual((code, out), (0, "STATE=OK\n"))
        self.assertEqual(self.calls, [(self.URL, p.HEARTBEAT_TIMEOUT_S)])

    def test_ping_when_incident(self):
        code, out, _ = self._main(p.STATE_INCIDENT)
        self.assertEqual((code, out), (0, "STATE=INCIDENT\n"))
        self.assertEqual(len(self.calls), 1)

    def test_ping_errors_never_fail_the_probe(self):
        import socket
        errors = [socket.timeout("timed out"), p.urllib.error.URLError("unreachable " + self.URL),
                  p.urllib.error.HTTPError(self.URL, 500, "boom", {}, None), OSError("down")]
        for err in errors:
            with self.subTest(err=type(err).__name__):
                self.fail_with = err
                code, out, stderr = self._main()
                self.assertEqual((code, out), (0, "STATE=OK\n"))
                self.assertNotIn("hc-ping.com", stderr)  # l'URL est un secret : jamais journalisée
                self.assertLessEqual(len(stderr.splitlines()), 1)

    def test_crash_sends_no_heartbeat(self):
        import contextlib
        import io
        p.run = lambda *a, **k: (_ for _ in ()).throw(OSError("disk full"))
        out = io.StringIO()
        with contextlib.redirect_stdout(out), contextlib.redirect_stderr(io.StringIO()):
            code = p.main()
        self.assertEqual((code, out.getvalue(), self.calls), (1, "", []))


if __name__ == "__main__":
    unittest.main()

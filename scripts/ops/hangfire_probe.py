#!/usr/bin/env python3
"""Sonde de /health de la prod (alerte Hangfire, #505).

Lancée toutes les 5 min par une tâche planifiée Hermes en mode "monitor" (sans modèle).
Chaque exécution :
  1. interroge https://api.houseflow.cloud/health et ajoute un échantillon au journal JSONL ;
  2. évalue l'état de la prod (OK / INCIDENT) avec une hystérésis (voir `evaluate`) ;
  3. ping le battement de cœur (dead man's switch, #592) si une URL est configurée : « la sonde tourne » ;
  4. imprime UNE ligne stable, sans horodatage : `STATE=OK` ou `STATE=INCIDENT`.

Hermes ne réveille un agent que lorsque cette sortie change : une alerte par incident, un
message "rétabli" au retour à OK. Toute erreur inattendue sort sur stderr avec un code != 0
(visible dans `hermes cron runs`) et n'imprime rien sur stdout : jamais de fausse alerte.

Battement de cœur : URL dans `HF_PROBE_HEARTBEAT_URL`, sinon première ligne de
`~/.config/houseflow/heartbeat-url` (hors dépôt) ; variable définie mais vide = désactivé. Sans URL : aucun ping. Un ping raté ne change ni la sortie ni le code de sortie.

Python 3, bibliothèque standard seulement. Documentation : docs/operations/hangfire-alert.md, docs/operations/monitoring.md
"""
from __future__ import annotations

import json
import os
import sys
import time
import urllib.error
import urllib.request
from dataclasses import dataclass
from pathlib import Path

OK = "ok"            # 200 + corps "Healthy"
FAIL = "fail"        # 503, autre corps, API injoignable alors que le réseau de la VM fonctionne
UNKNOWN = "unknown"  # la VM elle-même n'a plus Internet : échantillon ignoré par la règle

STATE_OK = "OK"
STATE_INCIDENT = "INCIDENT"

DEFAULT_URL = "https://api.houseflow.cloud/health"
DEFAULT_CONTROL_URL = "https://api.github.com"
HTTP_TIMEOUT_S = 10
HEARTBEAT_TIMEOUT_S = 5
HEARTBEAT_FILE = Path(".config") / "houseflow" / "heartbeat-url"  # relatif au répertoire personnel
RETENTION_S = 2 * 3600


@dataclass(frozen=True)
class Config:
    window_s: int = 60 * 60          # fenêtre de la règle de déclenchement
    min_samples: int = 6             # échantillons connus minimum dans la fenêtre pour déclencher
    recovery_s: int = 30 * 60        # fenêtre 100 % saine exigée pour revenir à OK
    recovery_min_samples: int = 3    # échantillons connus minimum dans cette fenêtre


def config_from_env(env=os.environ) -> Config:
    d = Config()
    return Config(
        window_s=int(env.get("HF_PROBE_WINDOW_MIN", d.window_s // 60)) * 60,
        min_samples=int(env.get("HF_PROBE_MIN_SAMPLES", d.min_samples)),
        recovery_s=int(env.get("HF_PROBE_RECOVERY_MIN", d.recovery_s // 60)) * 60,
        recovery_min_samples=int(env.get("HF_PROBE_RECOVERY_SAMPLES", d.recovery_min_samples)),
    )


def evaluate(samples, previous_state, now, config=Config()):
    """Décide de l'état à partir des échantillons (liste de dicts {"ts", "result"}).

    Fonction pure, sans réseau ni fichier.
    - OK -> INCIDENT : au moins `min_samples` échantillons connus sur `window_s` et plus de la
      moitié en échec (et non "en continu" : #504 redémarre l'API, /health oscille pendant la panne).
    - INCIDENT -> OK : seulement si `recovery_s` ne contient que des échantillons sains
      (au moins `recovery_min_samples`). Sinon l'incident continue (pas de rebond).
    Les échantillons `unknown` (VM hors ligne) sont ignorés dans les deux cas.
    """
    known = [s for s in samples if s["result"] in (OK, FAIL)]

    if previous_state == STATE_INCIDENT:
        recent = [s for s in known if now - s["ts"] <= config.recovery_s]
        if len(recent) >= config.recovery_min_samples and all(s["result"] == OK for s in recent):
            return STATE_OK
        return STATE_INCIDENT

    window = [s for s in known if now - s["ts"] <= config.window_s]
    fails = sum(1 for s in window if s["result"] == FAIL)
    if len(window) >= config.min_samples and fails * 2 > len(window):
        return STATE_INCIDENT
    return STATE_OK


def _fetch(url, method="GET"):
    req = urllib.request.Request(url, method=method, headers={"User-Agent": "houseflow-health-probe"})
    with urllib.request.urlopen(req, timeout=HTTP_TIMEOUT_S) as resp:
        return resp.status, resp.read(1024).decode("utf-8", errors="replace")


def probe(url, control_url):
    """Un échantillon : (result, http_code | None)."""
    try:
        code, body = _fetch(url)
        return (OK if code == 200 and body.strip() == "Healthy" else FAIL), code
    except urllib.error.HTTPError as e:  # le serveur a répondu (503...) : le réseau de la VM va bien
        return FAIL, e.code
    except Exception:  # DNS, TLS, timeout, connexion refusée : API injoignable ou VM hors ligne ?
        pass
    try:
        _fetch(control_url, method="HEAD")
    except urllib.error.HTTPError:
        pass  # le contrôle a répondu : Internet fonctionne
    except Exception:
        return UNKNOWN, None
    return FAIL, None


def load_samples(path):
    samples = []
    try:
        lines = path.read_text(encoding="utf-8").splitlines()
    except FileNotFoundError:
        return samples
    for line in lines:
        try:
            s = json.loads(line)
            samples.append({"ts": int(s["ts"]), "result": s["result"], "code": s.get("code")})
        except (ValueError, KeyError, TypeError):
            continue  # ligne corrompue : ignorée
    return samples


def load_state(path):
    try:
        data = json.loads(path.read_text(encoding="utf-8"))
        if data.get("state") in (STATE_OK, STATE_INCIDENT):
            return data["state"], int(data.get("since", 0))
    except (FileNotFoundError, ValueError, AttributeError, TypeError):
        pass
    return STATE_OK, 0


def _atomic_write(path, text):
    tmp = path.with_suffix(path.suffix + ".tmp")
    tmp.write_text(text, encoding="utf-8")
    os.replace(tmp, path)


def run(env=os.environ, now=None):
    now = int(time.time() if now is None else now)
    state_dir = Path(env.get("HF_PROBE_STATE_DIR") or Path.home() / ".local" / "state" / "houseflow")
    state_dir.mkdir(parents=True, exist_ok=True)
    samples_path = state_dir / "health-probe.jsonl"
    state_path = state_dir / "health-probe.state"

    result, code = probe(env.get("HF_PROBE_URL", DEFAULT_URL),
                         env.get("HF_PROBE_CONTROL_URL", DEFAULT_CONTROL_URL))
    samples = [s for s in load_samples(samples_path) if now - s["ts"] <= RETENTION_S]
    samples.append({"ts": now, "result": result, "code": code})
    _atomic_write(samples_path, "".join(json.dumps(s) + "\n" for s in samples))

    config = config_from_env(env)
    previous, since = load_state(state_path)
    state = evaluate(samples, previous, now, config)
    if state != previous or not state_path.exists():
        record = {"state": state, "since": now}
        if state == STATE_INCIDENT:
            # Début de l'incident : premier échec de la fenêtre, plus utile que l'heure de détection.
            fails = [s["ts"] for s in samples if s["result"] == FAIL and now - s["ts"] <= config.window_s]
            record["since"] = min(fails) if fails else now
        elif previous == STATE_INCIDENT:
            record["last_incident"] = {"start": since, "end": now}  # pour le message "rétabli"
        _atomic_write(state_path, json.dumps(record) + "\n")
    return state


def heartbeat_url(env=os.environ, home=None):
    """URL du battement de cœur : variable d'environnement, sinon fichier hors dépôt, sinon None.

    Une variable définie mais vide désactive le battement (tâche d'essai) : le fichier n'est alors pas lu.
    """
    if "HF_PROBE_HEARTBEAT_URL" in env:
        return env["HF_PROBE_HEARTBEAT_URL"].strip() or None
    try:
        lines = ((home or Path.home()) / HEARTBEAT_FILE).read_text(encoding="utf-8").splitlines()
    except (OSError, ValueError, RuntimeError):
        return None
    return lines[0].strip() or None if lines else None


def send_heartbeat(url):
    """Ping GET de l'URL de battement. Tout échec est avalé (une ligne sur stderr au plus, jamais sur stdout)."""
    try:
        req = urllib.request.Request(url, headers={"User-Agent": "houseflow-health-probe"})
        with urllib.request.urlopen(req, timeout=HEARTBEAT_TIMEOUT_S) as resp:
            resp.read(256)
    except Exception as e:  # service injoignable, timeout, HTTP 5xx : jamais fatal pour la sonde
        # Le type seulement : le message d'une URLError peut contenir l'URL, qui est un secret.
        print(f"hangfire_probe: battement de cœur non envoyé ({type(e).__name__})", file=sys.stderr)


def main():
    try:
        state = run()
    except Exception as e:  # sortie en erreur, rien sur stdout : Hermes signale la panne de la sonde
        print(f"hangfire_probe: {type(e).__name__}: {e}", file=sys.stderr)
        return 1  # pas de battement : une sonde qui plante en boucle finit par déclencher « sonde muette »
    try:
        url = heartbeat_url()
        if url:
            send_heartbeat(url)
    except Exception as e:  # le battement ne doit jamais faire échouer la sonde
        print(f"hangfire_probe: battement de cœur ignoré ({type(e).__name__})", file=sys.stderr)
    print(f"STATE={state}")
    return 0


if __name__ == "__main__":
    sys.exit(main())

#!/usr/bin/env bash
#
# Test for write-runtime-config.sh (#439): without a PostHog key the file carries no `PostHogKey` (analytics off),
# with a valid key it does, and a malformed key fails the deployment. Run by `pr.yml`.

set -euo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")"
script=./write-runtime-config.sh
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
failures=0

check() { # <description> <0 when the condition holds>
  if [ "$2" -eq 0 ]; then echo "OK   $1"; else echo "FAIL $1"; failures=$((failures + 1)); fi
}

run() { bash "$script" "$work" https://api.example.test false "$@" >/dev/null 2>&1; }
ok() { "$@" >/dev/null 2>&1 && echo 0 || echo 1; }

check "no key argument: succeeds" "$(ok run)"
check "no key argument: no PostHogKey written" "$(ok test "$(grep -c PostHogKey "$work/appsettings.json" || true)" = 0)"

check "empty key: succeeds" "$(ok run "")"
check "empty key: no PostHogKey written" "$(ok test "$(grep -c PostHogKey "$work/appsettings.json" || true)" = 0)"

check "valid key: succeeds" "$(ok run phc_AbC123)"
check "valid key: PostHogKey written" "$(ok grep -q '"PostHogKey": "phc_AbC123"' "$work/appsettings.json")"
check "valid key: file is valid JSON" "$(ok python3 -c "import json,sys; json.load(open(sys.argv[1]))" "$work/appsettings.json")"

for bad in "abc123" "phc_" "phc_a b" 'phc_a"b' "phc_a;b" "null"; do
  if run "$bad"; then check "malformed key '$bad' rejected" 1; else check "malformed key '$bad' rejected" 0; fi
done

exit "$((failures > 0))"

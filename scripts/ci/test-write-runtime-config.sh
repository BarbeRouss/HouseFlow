#!/usr/bin/env bash
#
# Test for write-runtime-config.sh (#439): without a PostHog key the file carries no `PostHogKey` (analytics off),
# with a valid key it does, and a malformed key fails the deployment. It also covers the security headers of the
# Static Web App (#537): the {API_ORIGIN} and {IMPORTMAP_HASH} tokens of staticwebapp.config.json are resolved, the hash
# equals the one `openssl` computes on the import map (an implementation independent of the script). Run by `pr.yml`.

set -euo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")"
script=./write-runtime-config.sh
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
failures=0

check() { # <description> <0 when the condition holds>
  if [ "$2" -eq 0 ]; then echo "OK   $1"; else echo "FAIL $1"; failures=$((failures + 1)); fi
}

# Fixtures: an index.html whose import map holds a multi-line body (the exact bytes are hashed) and a config with the tokens.
importmap=$'{\n  "imports": { "./_framework/dotnet.js": "./_framework/dotnet.abc123.js" }\n}'
write_fixtures() {
  printf '<html><head>\n<script type="importmap">%s</script>\n<script src="js/app.js"></script></head></html>\n' "$importmap" > "$work/index.html"
  cat > "$work/staticwebapp.config.json" <<'JSON'
{
  "globalHeaders": {
    "Content-Security-Policy-Report-Only": "default-src 'self'; script-src 'self' {IMPORTMAP_HASH}; connect-src 'self' {API_ORIGIN} https://eu.i.posthog.com",
    "X-Frame-Options": "DENY"
  },
  "navigationFallback": { "exclude": ["/*.{png,svg}"] }
}
JSON
}
write_fixtures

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

# --- Security headers (#537) ---
write_fixtures
expected_hash=$(printf '%s' "$importmap" | openssl dgst -sha256 -binary | base64)
check "headers: script succeeds with a full wwwroot" "$(ok bash "$script" "$work" https://api.example.test:8443/base/path false)"
check "headers: config is valid JSON" "$(ok python3 -c "import json,sys; json.load(open(sys.argv[1]))" "$work/staticwebapp.config.json")"
check "headers: import map hash equals the openssl one" "$(ok grep -qF "script-src 'self' 'sha256-$expected_hash';" "$work/staticwebapp.config.json")"
check "headers: API origin without path, with port" "$(ok grep -qF "connect-src 'self' https://api.example.test:8443 https://eu.i.posthog.com" "$work/staticwebapp.config.json")"
check "headers: no token left" "$(ok test "$(grep -c '{API_ORIGIN}\|{IMPORTMAP_HASH}' "$work/staticwebapp.config.json" || true)" = 0)"
check "headers: unrelated braces untouched" "$(ok grep -qF '/*.{png,svg}' "$work/staticwebapp.config.json")"

write_fixtures
printf '<html><head><script src="js/app.js"></script></head></html>\n' > "$work/index.html"
if run; then check "headers: missing import map rejected" 1; else check "headers: missing import map rejected" 0; fi

write_fixtures
rm "$work/staticwebapp.config.json"
if run; then check "headers: missing staticwebapp.config.json rejected" 1; else check "headers: missing staticwebapp.config.json rejected" 0; fi

write_fixtures
sed -i 's/{API_ORIGIN}/{API_ORIGIN} {UNKNOWN_TOKEN}/' "$work/staticwebapp.config.json"
if run; then check "headers: unknown leftover token rejected" 1; else check "headers: unknown leftover token rejected" 0; fi

exit "$((failures > 0))"

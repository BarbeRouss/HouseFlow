#!/usr/bin/env bash
#
# verify.sh — does a preview (or staging) really answer? (issues #352, #411)
#
#   verify.sh <id>      <id>: PR number, or `staging`
#
# Queries the LXC's LOCAL Traefik by the public host name, exactly as the homelab's Traefik
# will: without this check, a "successful" deployment could serve nothing.
#   - the front (`/`) and the API (`/health`) answer 200 (retries: 2 minutes at most);
#   - the front's `appsettings.json` points to THIS environment's API;
#   - CORS: a preflight request (OPTIONS) coming from the front is allowed, with cookies — without which
#     the login fails in the browser even though everything answers 200.
# Fails (code 1) on the first discrepancy, listing them all. Setting: PREVIEW_ZONE (default: houseflow.cloud for staging, pr.houseflow.cloud for a PR).

set -euo pipefail

id="${1:-}"
[[ "$id" =~ ^([1-9][0-9]*|staging)$ ]] || {
  echo "usage: verify.sh <PR number | staging>" >&2
  exit 2
}
default_zone="pr.houseflow.cloud"
[ "$id" != "staging" ] || default_zone="houseflow.cloud"
zone="${PREVIEW_ZONE:-$default_zone}"
front="$id.$zone"
api="api-$id.$zone"
project="pr-$id"
[ "$id" != "staging" ] || project="staging"

code() { curl -sS -o /dev/null -w '%{http_code}' --max-time 10 -H "Host: $1" "http://localhost$2" 2>/dev/null || true; }

wait_for() {
  local host="$1" path="$2" got=""
  for _ in $(seq 1 24); do
    got=$(code "$host" "$path")
    [ "$got" = "200" ] && {
      echo "OK  http://$host$path → 200"
      return 0
    }
    sleep 5
  done
  echo "::error::http://$host$path (via the local Traefik) answers '${got:-no response}', expected 200"
  return 1
}

fail=0
wait_for "$front" "/" || fail=1
wait_for "$api" "/health" || fail=1

# The front must point to THIS environment's API (configuration set at startup).
if config=$(curl -fsS --max-time 10 -H "Host: $front" "http://localhost/appsettings.json"); then
  echo "appsettings.json: $config"
  jq -e --arg u "https://$api" '.ApiBaseUrl == $u' <<<"$config" >/dev/null ||
    {
      echo "::error::the front does not point to https://$api"
      fail=1
    }
else
  echo "::error::http://$front/appsettings.json does not answer"
  fail=1
fi

# CORS: preflight request from a browser on the front, to the API.
origin="https://$front"
if headers=$(curl -sS -D - -o /dev/null --max-time 10 -X OPTIONS -H "Host: $api" \
  -H "Origin: $origin" -H "Access-Control-Request-Method: GET" -H "Access-Control-Request-Headers: authorization" \
  "http://localhost/health"); then
  allow_origin=$(grep -i '^access-control-allow-origin:' <<<"$headers" | head -n 1 | cut -d' ' -f2- | tr -d '\r')
  allow_credentials=$(grep -i '^access-control-allow-credentials:' <<<"$headers" | head -n 1 | cut -d' ' -f2- | tr -d '\r')
  if [ "$allow_origin" = "$origin" ] && [ "${allow_credentials,,}" = "true" ]; then
    echo "OK  CORS: $origin allowed, with cookies"
  else
    echo "::error::CORS: Access-Control-Allow-Origin '${allow_origin:-absent}' (expected $origin), Access-Control-Allow-Credentials '${allow_credentials:-absent}' (expected true)"
    fail=1
  fi
else
  echo "::error::CORS: the OPTIONS request on http://$api failed"
  fail=1
fi

if [ "$fail" -ne 0 ]; then
  docker compose -p "$project" ps -a || true
  exit 1
fi

#!/usr/bin/env bash
# Writes the runtime configuration of the Blazor frontend into a published wwwroot.
#
#   write-runtime-config.sh <wwwroot> <api-base-url> <demo-mode> [<posthog-key>]
#
# Blazor WebAssembly has no server process: it reads this file over HTTP at
# startup (src/HouseFlow.Web/Program.cs, LoadRuntimeConfigAsync). It is therefore a
# static file like any other, and nothing requires freezing it at build time — freezing it
# is even what prevents sharing an artifact between environments, since the
# API URL is only known once the environment has been applied.
#
# Hence this script, called after `terraform apply` and before the upload, by
# production as well as by the PR environments: a single compiled wwwroot, tailored
# to its environment at the last moment.
#
# The optional 4th argument is the public PostHog project key (#439, product analytics). Only the production
# deployment passes it: without it (empty or absent) `PostHogKey` is not written, the frontend turns analytics
# and the cookie banner off, and nothing ever contacts PostHog. That is how every other environment stays silent.
#
# It also completes the security headers of the Static Web App (#537): `staticwebapp.config.json` carries two
# tokens in its Content-Security-Policy-Report-Only header, which only the deployment knows.
#   {API_ORIGIN}      scheme://host[:port] of <api-base-url> (connect-src)
#   {IMPORTMAP_HASH}  'sha256-<base64>' of the exact bytes of the inline <script type="importmap"> of the published
#                     index.html (script-src; the import map is filled at publish time, so its hash changes per build)
# HouseFlow.WebHost applies the same header values from the same file (Program.cs), computing both tokens itself.
#
# The keys are in PascalCase on purpose: the frontend reads them with JsonDocument,
# which is case-sensitive. Renaming them would silently break the reading.
set -euo pipefail

wwwroot=${1:?"usage: write-runtime-config.sh <wwwroot> <api-base-url> <demo-mode> [<posthog-key>]"}
api_base_url=${2:?"missing API URL"}
demo_mode=${3:?"missing demo mode"}
posthog_key=${4:-}

[ -d "$wwwroot" ] || { echo "::error::wwwroot not found: $wwwroot" >&2; exit 1; }

# The `:?` guards above cover missing and empty values. What remains are non-empty
# but aberrant values — `terraform output -raw` returns the string "null" when the
# output is null, and an http:// URL would be blocked by the browser on an https
# page. Without this check, the frontend would silently start against an unreachable API,
# which is exactly the failure this script exists to prevent.
case "$api_base_url" in
  https://*) ;;
  *) echo "::error::unexpected API URL: '$api_base_url' (https:// expected)" >&2; exit 1 ;;
esac

case "$demo_mode" in
  true|false) ;;
  *) echo "::error::unexpected demo mode: '$demo_mode' (true or false expected)" >&2; exit 1 ;;
esac

# A PostHog project key is public and looks like phc_XXXX; anything else would end up in a script call.
if [ -n "$posthog_key" ]; then
  case "$posthog_key" in
    phc_*[!A-Za-z0-9]*|phc_) echo "::error::unexpected PostHog key (phc_ followed by letters and digits expected)" >&2; exit 1 ;;
    phc_*) ;;
    *) echo "::error::unexpected PostHog key (phc_ followed by letters and digits expected)" >&2; exit 1 ;;
  esac
  printf '{ "ApiBaseUrl": "%s", "DemoMode": "%s", "PostHogKey": "%s" }\n' "$api_base_url" "$demo_mode" "$posthog_key" \
    > "$wwwroot/appsettings.json"
else
  printf '{ "ApiBaseUrl": "%s", "DemoMode": "%s" }\n' "$api_base_url" "$demo_mode" \
    > "$wwwroot/appsettings.json"
fi

echo "Runtime configuration written to $wwwroot/appsettings.json:"
cat "$wwwroot/appsettings.json"

# Security headers of the Static Web App: resolve the two tokens of staticwebapp.config.json (see the header of this
# file). Fails when the file or the import map is missing, or when a token is left over: a silently absent policy
# would be a security regression nobody sees.
python3 - "$wwwroot" "$api_base_url" <<'PY'
import base64, hashlib, json, re, sys

wwwroot, api_base_url = sys.argv[1], sys.argv[2]

def fail(message):
    print(f"::error::{message}", file=sys.stderr)
    sys.exit(1)

# Origin = scheme://host[:port]; the character set is restricted because the value ends up in a CSP.
origin = re.match(r"^(https://[A-Za-z0-9.-]+(?::[0-9]{1,5})?)(?:[/?#].*)?$", api_base_url)
if not origin:
    fail(f"cannot derive an origin from the API URL: '{api_base_url}'")

try:
    index = open(f"{wwwroot}/index.html", "rb").read()
except OSError:
    fail(f"index.html not found in {wwwroot}")
importmap = re.search(rb'<script type="importmap">(.*?)</script>', index, re.DOTALL)
if not importmap:
    fail("no inline <script type=\"importmap\"> in index.html: cannot compute the script-src hash")
digest = base64.b64encode(hashlib.sha256(importmap.group(1)).digest()).decode()

path = f"{wwwroot}/staticwebapp.config.json"
try:
    config = open(path, encoding="utf-8").read()
except OSError:
    fail(f"staticwebapp.config.json not found in {wwwroot}")
config = config.replace("{API_ORIGIN}", origin.group(1)).replace("{IMPORTMAP_HASH}", f"'sha256-{digest}'")
if re.search(r"\{[A-Z_]+\}", config):
    fail("staticwebapp.config.json still has an unresolved {TOKEN}")
json.loads(config)
open(path, "w", encoding="utf-8", newline="").write(config)
print(f"Security headers resolved in {path} (API origin {origin.group(1)}, import map sha256-{digest})")
PY

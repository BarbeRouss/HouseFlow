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

#!/usr/bin/env bash
#
# API contract check (#425, ADR-003: docs/architecture/adr-003-api-versioning.md).
#
#   check-api-contract.sh <base-openapi.yaml> <pr-openapi.yaml>
#
# Compares the contract of the PR base with the one of the PR, public operations only (the
# operations marked `x-internal: true` are removed from both sides first, so a public operation
# that becomes internal shows up as a removal and an internal one that becomes public as an
# addition: ADR-003 §4). A breaking change (level `err` of `oasdiff breaking`, plus the overrides of
# oasdiff-severity.txt) requires a higher `info.version`:
#   - base in 0.y.z  : MAJOR or MINOR must go up (no deprecation required);
#   - base >= 1.0.0  : MAJOR must go up.
# A version that goes down is always refused. Exit codes: 0 pass, 1 contract check failed,
# 2 tooling error.
#
# oasdiff-severity.txt (no comment allowed in that file) adds to the oasdiff defaults what ADR-003 asks:
# a documented error status removed from an operation is a break, and so is a value added to an enum
# used in a response (already `err` by default; listed so that a future default cannot relax it).
# The check ids change between oasdiff versions: when OASDIFF_VERSION moves in pr.yml, re-read
# `oasdiff checks changelog`.
#
# Needs oasdiff, yq (mikefarah, v4) and jq; OASDIFF can name the oasdiff binary.

set -euo pipefail

if [[ $# -ne 2 ]]; then
  echo "usage: $0 <base-openapi.yaml> <pr-openapi.yaml>" >&2
  exit 2
fi
base=$1
pr=$2
oasdiff=${OASDIFF:-oasdiff}
severity="$(dirname "${BASH_SOURCE[0]}")/oasdiff-severity.txt"

tooling_error() {
  echo "::error title=API contract::$*"
  exit 2
}

for tool in "$oasdiff" yq jq; do
  command -v "$tool" >/dev/null || tooling_error "$tool is required"
done
[[ -f $base && -f $pr ]] || tooling_error "contract file not found ($base, $pr)"

summary_file=${GITHUB_STEP_SUMMARY:-/dev/null}
say() { # stdout and job summary
  echo "$*"
  echo "$*" >>"$summary_file"
}

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT

if cmp -s "$base" "$pr"; then
  say "### API contract"
  say "Contract unchanged: nothing to compare."
  exit 0
fi

# Public operations only: drop every `x-internal: true` operation, then the paths left without operation.
public_only='
  del(.paths[][] | select(tag == "!!map" and .x-internal == true)) |
  del(.paths[] | select(([keys[] | select(. == "get" or . == "put" or . == "post" or . == "delete" or . == "patch" or . == "head" or . == "options" or . == "trace")] | length) == 0))'
yq "$public_only" "$base" >"$work/base.yaml" || tooling_error "cannot read $base"
yq "$public_only" "$pr" >"$work/pr.yaml" || tooling_error "cannot read $pr"

semver() { # prints "major minor patch" or fails
  local v=${1%%[-+]*}
  [[ $v =~ ^([0-9]+)\.([0-9]+)\.([0-9]+)$ ]] || return 1
  echo "${BASH_REMATCH[1]} ${BASH_REMATCH[2]} ${BASH_REMATCH[3]}"
}
base_version=$(yq '.info.version' "$base")
pr_version=$(yq '.info.version' "$pr")
read -r b_major b_minor b_patch < <(semver "$base_version") || tooling_error "info.version of the base is not MAJOR.MINOR.PATCH: '$base_version'"
read -r p_major p_minor p_patch < <(semver "$pr_version") || tooling_error "info.version of the PR is not MAJOR.MINOR.PATCH: '$pr_version'"

base_n=$((b_major * 1000000 + b_minor * 1000 + b_patch))
pr_n=$((p_major * 1000000 + p_minor * 1000 + p_patch))
# Components above 999 would break the arithmetic comparison above.
((b_minor < 1000 && b_patch < 1000 && p_minor < 1000 && p_patch < 1000)) || tooling_error "MINOR and PATCH must stay under 1000"

breaking_json=$("$oasdiff" breaking "$work/base.yaml" "$work/pr.yaml" --severity-levels "$severity" -f json) ||
  tooling_error "oasdiff breaking failed"
changelog_json=$("$oasdiff" changelog "$work/base.yaml" "$work/pr.yaml" --severity-levels "$severity" -f json) ||
  tooling_error "oasdiff changelog failed"

# oasdiff levels: 1 info, 2 warn, 3 err.
list() { jq -r --argjson level "$1" '.[] | select(.level == $level) | "- `\(.operation) \(.path)` [\(.id)] \(.text)"' <<<"$2"; }
breaking=$(list 3 "$breaking_json")
warnings=$(list 2 "$breaking_json")
changes=$(jq 'length' <<<"$changelog_json")

if ((b_major == 0)); then
  expected="0.$((b_minor + 1)).0"
  rule="the base is in 0.y.z (pre-launch phase, ADR-003 §2 bis): MAJOR or MINOR must increase"
  ((p_major > b_major || (p_major == b_major && p_minor > b_minor))) && bumped=1 || bumped=0
else
  expected="$((b_major + 1)).0.0"
  rule="the base is in $b_major.y.z: MAJOR must increase (ADR-003 §2)"
  ((p_major > b_major)) && bumped=1 || bumped=0
fi

say "### API contract"
say "Version: \`$base_version\` (base) → \`$pr_version\` (PR)."

failed=0
if ((pr_n < base_n)); then
  echo "::error title=API contract::info.version goes down ($base_version → $pr_version)"
  say "**Failed**: \`info.version\` goes down. It must be \`$base_version\` or more."
  failed=1
fi

if [[ -n $breaking ]]; then
  if ((bumped)); then
    say "Breaking changes **accepted** (version bumped, $rule):"
    say "$breaking"
  else
    while IFS= read -r line; do echo "::error title=API contract::breaking change: ${line#- }"; done <<<"$breaking"
    say "**Failed**: breaking change detected, \`info.version\` must go from \`$base_version\` to \`$expected\` or more ($rule)."
    say "$breaking"
    failed=1
  fi
fi

if [[ -n $warnings ]]; then
  say "Warnings (do not fail the check):"
  say "$warnings"
fi

if [[ -z $breaking ]] && ((changes > 0)) && ((pr_n == base_n)); then
  say "Note: contract change without version bump (compatible: no break, \`info.version\` unchanged)."
fi
if [[ -z $breaking ]] && ((changes > 0)); then
  say "No breaking change on the public contract."
fi
if [[ -z $breaking && -z $warnings ]] && ((changes == 0)); then
  say "No change on the public contract (internal operations and non-contract edits are ignored)."
fi

exit "$failed"

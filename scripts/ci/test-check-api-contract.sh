#!/usr/bin/env bash
#
# Test for check-api-contract.sh (#425): runs it on the minimal contracts of
# scripts/ci/testdata/api-contract/ and checks the exit code and the message of each case.
# Every fixture is base.yaml plus one change; `info.version` is rewritten per case. Run by `pr.yml`
# (job api-contract), needs oasdiff, yq and jq like the script.

set -euo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")"
check=./check-api-contract.sh
dir=testdata/api-contract
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
failures=0

# versioned <fixture> <version> -> path of a copy of the fixture with that info.version
versioned() {
  local out="$work/$(basename "$1" .yaml)-$2.yaml"
  sed -E "s/^  version: .*/  version: $2/" "$dir/$1" >"$out"
  echo "$out"
}

# case <label> <base> <pr> <expected exit> <expected text in the output>
case_() {
  local label=$1 base=$2 pr=$3 expected_rc=$4 expected_text=$5 output rc=0
  output=$("$check" "$base" "$pr" 2>&1) || rc=$?
  if [[ $rc -eq $expected_rc ]] && grep -qF -- "$expected_text" <<<"$output"; then
    echo "OK   $label"
  else
    echo "FAIL $label (exit $rc, expected $expected_rc, expected text: $expected_text)"
    echo "$output" | sed 's/^/     | /'
    failures=$((failures + 1))
  fi
}

base_0=$(versioned base.yaml 0.6.1)
base_1=$(versioned base.yaml 1.2.0)

# Breaking change in 0.y.z: MINOR (or MAJOR) must go up, PATCH is not enough.
case_ "0.y.z: breaking, no version change: refused" "$base_0" "$(versioned break-route-removed.yaml 0.6.1)" 1 "must go from \`0.6.1\` to \`0.7.0\` or more"
case_ "0.y.z: breaking, PATCH bump only: refused" "$base_0" "$(versioned break-route-removed.yaml 0.6.2)" 1 "must go from \`0.6.1\` to \`0.7.0\` or more"
case_ "0.y.z: breaking, MINOR bump: accepted" "$base_0" "$(versioned break-route-removed.yaml 0.7.0)" 0 "Breaking changes **accepted**"
case_ "0.y.z: breaking, MAJOR bump: accepted" "$base_0" "$(versioned break-route-removed.yaml 1.0.0)" 0 "Breaking changes **accepted**"

# Breaking change from 1.0.0: MAJOR must go up.
case_ "1.y.z: breaking, MINOR bump: refused" "$base_1" "$(versioned break-route-removed.yaml 1.3.0)" 1 "must go from \`1.2.0\` to \`2.0.0\` or more"
case_ "1.y.z: breaking, MAJOR bump: accepted" "$base_1" "$(versioned break-route-removed.yaml 2.0.0)" 0 "Breaking changes **accepted**"

# Every breaking change is listed, with its operation.
case_ "the message names the operation and the kind of break" "$base_0" "$(versioned break-route-removed.yaml 0.6.1)" 1 "GET /exposed"
case_ "enum value added in a response: refused" "$base_0" "$(versioned break-enum-added.yaml 0.6.1)" 1 "response-property-enum-value-added"
case_ "error status removed from a response: refused" "$base_0" "$(versioned break-error-status-removed.yaml 0.6.1)" 1 "response-non-success-status-removed"
case_ "public operation made internal: refused" "$base_0" "$(versioned break-public-became-internal.yaml 0.6.1)" 1 "GET /exposed"
case_ "public operation made internal, MINOR bump: accepted" "$base_0" "$(versioned break-public-became-internal.yaml 0.7.0)" 0 "Breaking changes **accepted**"

# Internal operations never fail the check.
case_ "internal operation changed in a breaking way: ignored" "$base_0" "$(versioned internal-route-changed.yaml 0.6.1)" 0 "No change on the public contract"
case_ "internal operation removed: ignored" "$base_0" "$(versioned internal-route-removed.yaml 0.6.1)" 0 "No change on the public contract"

# Compatible changes.
case_ "internal operation made public: compatible, flagged without bump" "$base_0" "$(versioned internal-became-public.yaml 0.6.1)" 0 "contract change without version bump"
case_ "route added without version bump: passes and says so" "$base_0" "$(versioned compatible-route-added.yaml 0.6.1)" 0 "contract change without version bump"
if output=$("$check" "$base_0" "$(versioned compatible-route-added.yaml 0.7.0)" 2>&1) && ! grep -qF "without version bump" <<<"$output"; then
  echo "OK   route added with MINOR bump: passes silently"
else
  echo "FAIL route added with MINOR bump should pass without the note"
  echo "$output" | sed 's/^/     | /'
  failures=$((failures + 1))
fi
case_ "contract unchanged: nothing to compare" "$base_0" "$base_0" 0 "Contract unchanged"

# A version that goes down is refused, even without any other change.
case_ "version goes down: refused" "$base_0" "$(versioned base.yaml 0.6.0)" 1 "info.version goes down"

exit "$((failures > 0))"

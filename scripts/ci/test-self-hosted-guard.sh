#!/usr/bin/env bash
#
# Test for check-self-hosted-guard.sh: it accepts the `ok-*.yml` files and fails on each
# `bad-*.yml` file in scripts/ci/testdata/self-hosted-guard/. Run by `pr.yml`.

set -euo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")"
guard=./check-self-hosted-guard.sh
dir=testdata/self-hosted-guard
failures=0

for file in "$dir"/ok-*.yml; do
  if "$guard" "$file" >/dev/null 2>&1; then
    echo "OK   $file accepted"
  else
    echo "FAIL $file should have been accepted"
    "$guard" "$file" || true
    failures=$((failures + 1))
  fi
done

for file in "$dir"/bad-*.yml; do
  if output=$("$guard" "$file" 2>&1); then
    echo "FAIL $file should have been rejected"
    failures=$((failures + 1))
  elif grep -q '^::error file=' <<<"$output"; then
    echo "OK   $file rejected"
  else
    echo "FAIL $file: failed without a violation message (tooling error?)"
    echo "$output"
    failures=$((failures + 1))
  fi
done

exit "$((failures > 0))"

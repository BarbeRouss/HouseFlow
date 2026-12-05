#!/usr/bin/env bash
#
# purge-preview-images.sh — deletes versions of the previews' GHCR packages (issue #352).
#
#   purge-preview-images.sh pr <n>     the versions tagged `pr-<n>` of the three packages
#   purge-preview-images.sh orphans    the versions tagged `pr-<n>` of a CLOSED PR (never the
#                                      `staging` tag), the legacy `recette` tag (LEGACY #411), and the
#                                      untagged versions older than one day (previous contents of a
#                                      `pr-<n>` tag pushed again on every push)
#
# Runs on a HOSTED runner with `packages: write` (GITHUB_TOKEN); the repository must have the Admin
# role on each package (deploy/preview/README.md). Variables: GH_TOKEN, GITHUB_REPOSITORY.
# `provenance`/`sbom` are disabled at build time: an untagged version is never the attestation
# of a live image.

set -euo pipefail

readonly PACKAGES=(houseflow-preview-api houseflow-preview-web houseflow-preview-dbtools)
readonly UNTAGGED_MIN_AGE_SECONDS=86400

: "${GH_TOKEN:?GH_TOKEN is required}"
: "${GITHUB_REPOSITORY:?GITHUB_REPOSITORY is required}"
readonly OWNER="${GITHUB_REPOSITORY%%/*}"
readonly API_OWNER="users/${OWNER,,}" # user account (not an organization)

mode="${1:-}"
pr="${2:-}"
case "$mode" in
pr) [[ "$pr" =~ ^[1-9][0-9]*$ ]] || {
  echo "usage: $0 pr <n>" >&2
  exit 2
} ;;
orphans) ;;
*)
  echo "usage: $0 pr <n> | orphans" >&2
  exit 2
  ;;
esac

declare -A pr_state=()
state_of() {
  local n="$1"
  if [ -z "${pr_state[$n]:-}" ]; then
    pr_state[$n]=$(gh api "repos/$GITHUB_REPOSITORY/pulls/$n" --jq .state 2>/dev/null || echo unknown)
  fi
  printf '%s' "${pr_state[$n]}"
}

deleted=0
failed=0
for package in "${PACKAGES[@]}"; do
  # A package that was never published answers 404: nothing to delete.
  if ! versions=$(gh api --paginate "$API_OWNER/packages/container/$package/versions?per_page=100" \
    --jq '.[] | "\(.id)|\((.metadata.container.tags // []) | join(","))|\(now - (.updated_at | fromdateiso8601) | floor)"' 2>&1); then
    if grep -q 'Not Found\|404' <<<"$versions"; then
      echo "$package: package not found, nothing to delete."
      continue
    fi
    echo "::error::$package: cannot read the versions: $versions"
    failed=1
    continue
  fi

  # `|` and not a tab: `read` would merge the consecutive tabs of an empty field.
  while IFS='|' read -r id tags age; do
    [ -n "$id" ] || continue
    reason=""
    if [ "$mode" = "pr" ]; then
      case ",$tags," in *",pr-$pr,"*) reason="tag pr-$pr" ;; esac
    elif [ -z "$tags" ]; then
      [ "$age" -ge "$UNTAGGED_MIN_AGE_SECONDS" ] && reason="untagged version older than one day"
    else
      for tag in ${tags//,/ }; do
        if [[ "$tag" =~ ^pr-([0-9]+)$ ]] && [ "$(state_of "${BASH_REMATCH[1]}")" = "closed" ]; then
          reason="tag $tag, PR closed"
        elif [ "$tag" = "recette" ]; then
          # LEGACY(#411): former staging tag, never pushed again; to be removed later.
          reason="tag recette (former name of staging)"
        fi
      done
    fi
    [ -n "$reason" ] || continue

    if gh api -X DELETE "$API_OWNER/packages/container/$package/versions/$id" >/dev/null 2>&1; then
      echo "$package: version $id deleted ($reason)."
      deleted=$((deleted + 1))
    else
      echo "::error::$package: cannot delete version $id ($reason) — does the repository have the Admin role on the package?"
      failed=1
    fi
  done <<<"$versions"
done

echo "Versions deleted: $deleted."
exit "$failed"

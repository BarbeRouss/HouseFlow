#!/usr/bin/env bash
# Opens the annual GDPR review: a `Revue RGPD <year>` milestone and one issue per
# control of § 6.3 of docs/gdpr/README.md.
#
# The milestone name, its description, the issue titles and bodies (from the
# `.github/gdpr-controls/*.md` templates) are French on purpose: they are read by humans,
# and the milestone name is the idempotency key already carried by the existing issues.
#
# Called by .github/workflows/gdpr-annual-review.yml, but written to also run
# locally: a workflow that is not on `main` cannot be triggered, so `--dry-run`
# is the only way to check the logic before the merge.
#
#   scripts/ci/gdpr-annual-review.sh [--dry-run] [--year YYYY] [--control <template>]
#
# Contract:
#   - the milestone of the year is the idempotency key: if it exists, nothing is
#     created (an accidental manual trigger duplicates no issue);
#   - with `--control`, a single issue is opened, and only if the milestone does not
#     already carry an issue with the same title: this is the recovery path after a
#     failure in the middle of a cycle (rerun the missing control, one by one);
#   - all the templates are read and validated before anything is created, so that a
#     template error does not leave a half-opened cycle;
#   - `--dry-run` logs what would be created and only performs reads.
#
# A template is `.github/gdpr-controls/<control>.md`: its first line is the title
# (`# …`), the rest is the body of the issue. Two tokens are substituted: `{{year}}`
# and `{{blob}}` (prefix of the links to the repository files, on `main`).
#
# Environment: GH_TOKEN (or `gh auth login`); GH_REPO or GITHUB_REPOSITORY, otherwise
# the repository of the current directory.
set -euo pipefail

DRY_RUN=false
YEAR="$(date +%Y)"
CONTROL=""

while [[ $# -gt 0 ]]; do
  case "$1" in
    --dry-run) DRY_RUN=true; shift ;;
    --year)    YEAR="${2:?--year expects a value}"; shift 2 ;;
    --control) CONTROL="${2:?--control expects a value}"; shift 2 ;;
    -h|--help) sed -n '2,/^set -euo/p' "$0" | sed '$d'; exit 0 ;;
    *) echo "Unknown argument: $1" >&2; exit 2 ;;
  esac
done

# Labels carried by all the generated issues (taxonomy decision: no dedicated
# label, the milestone is what distinguishes these issues from the others).
LABELS=("type:tech-debt" "security" "priority:medium")

if ! [[ "$YEAR" =~ ^20[0-9]{2}$ ]]; then
  echo "Invalid year: '$YEAR' (expected: YYYY)." >&2
  exit 2
fi

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
TEMPLATES_DIR="$ROOT/.github/gdpr-controls"
MILESTONE="Revue RGPD $YEAR"

REPO="${GH_REPO:-${GITHUB_REPOSITORY:-}}"
if [[ -z "$REPO" ]]; then
  REPO="$(gh repo view --json nameWithOwner --jq .nameWithOwner)"
fi
BLOB="https://github.com/$REPO/blob/main"

# --- Templates: inventory and validation, before any write -----------------------------

shopt -s nullglob
ALL=("$TEMPLATES_DIR"/*.md)
shopt -u nullglob
if [[ ${#ALL[@]} -eq 0 ]]; then
  echo "No template in $TEMPLATES_DIR." >&2
  exit 1
fi

SELECTED=()
for f in "${ALL[@]}"; do
  slug="$(basename "$f" .md)"
  if [[ -n "$CONTROL" && "$slug" != "$CONTROL" ]]; then continue; fi
  SELECTED+=("$f")
done
if [[ ${#SELECTED[@]} -eq 0 ]]; then
  echo "Unknown control: '$CONTROL'. Available templates:" >&2
  for f in "${ALL[@]}"; do echo "  - $(basename "$f" .md)" >&2; done
  exit 2
fi

render() { # $1 = file; replaces the tokens
  local s
  s="$(cat "$1")"
  s="${s//\{\{year\}\}/$YEAR}"
  s="${s//\{\{blob\}\}/$BLOB}"
  printf '%s\n' "$s"
}

TITLES=()
BODIES=()
for f in "${SELECTED[@]}"; do
  first="$(head -n 1 "$f")"
  if [[ "$first" != "# "* ]]; then
    echo "Invalid template ($(basename "$f")): the first line must be a '# …' title." >&2
    exit 1
  fi
  rendered="$(render "$f")"
  body="$(printf '%s\n' "$rendered" | tail -n +2)"
  if [[ -z "${body//[[:space:]]/}" ]]; then
    echo "Invalid template ($(basename "$f")): empty body." >&2
    exit 1
  fi
  TITLES+=("[RGPD $YEAR] ${first#\# }")
  BODIES+=("$body")
done

# --- Milestone state ---------------------------------------------------------------------

existing="$(gh api "repos/$REPO/milestones?state=all&per_page=100" --paginate \
  --jq ".[] | select(.title == \"$MILESTONE\") | .number")"
MILESTONE_EXISTS=false
[[ -n "$existing" ]] && MILESTONE_EXISTS=true

if $MILESTONE_EXISTS && [[ -z "$CONTROL" ]]; then
  echo "The milestone '$MILESTONE' already exists (#$existing): nothing to create."
  exit 0
fi

# Titles already present in the milestone (--control mode only).
declare -A PRESENT=()
if $MILESTONE_EXISTS; then
  while IFS= read -r t; do
    [[ -n "$t" ]] && PRESENT["$t"]=1
  done < <(gh api "repos/$REPO/issues?milestone=$existing&state=all&per_page=100" --paginate --jq '.[].title')
fi

if ! $DRY_RUN; then
  # A missing label would make `gh issue create` fail in the middle of the cycle: check it first.
  for label in "${LABELS[@]}"; do
    if ! gh api "repos/$REPO/labels/$(printf '%s' "$label" | jq -sRr @uri)" >/dev/null 2>&1; then
      echo "The label '$label' does not exist in $REPO." >&2
      exit 1
    fi
  done
fi

# --- Creation ----------------------------------------------------------------------------

mode="Creating"
$DRY_RUN && mode="[dry-run] Would create"
if $MILESTONE_EXISTS; then
  echo "$mode in the existing milestone '$MILESTONE' (#$existing), control '$CONTROL' only."
else
  echo "$mode the milestone '$MILESTONE' with ${#SELECTED[@]} issue(s)."
  if ! $DRY_RUN; then
    gh api -X POST "repos/$REPO/milestones" \
      -f title="$MILESTONE" \
      -f description="Contrôles annuels du § 6.3 de docs/gdpr/README.md, ouverts par .github/workflows/gdpr-annual-review.yml. À fermer quand les contrôles de l'année sont tous clos et datés dans le dossier." \
      --jq '"Milestone created: #\(.number)"'
  fi
fi

label_args=()
for label in "${LABELS[@]}"; do label_args+=(--label "$label"); done

created=0
for i in "${!SELECTED[@]}"; do
  title="${TITLES[$i]}"
  if [[ -n "${PRESENT[$title]:-}" ]]; then
    echo "  = already present, skipped: $title"
    continue
  fi
  if $DRY_RUN; then
    echo "  + $title   [labels: ${LABELS[*]}]   [body: $(printf '%s\n' "${BODIES[$i]}" | wc -l) lines, from $(basename "${SELECTED[$i]}")]"
  else
    url="$(gh issue create --title "$title" --body "${BODIES[$i]}" --milestone "$MILESTONE" "${label_args[@]}")"
    echo "  + $title → $url"
  fi
  created=$((created + 1))
done

if $DRY_RUN; then
  echo "[dry-run] $created issue(s) would be created; nothing was written."
else
  echo "$created issue(s) created in '$MILESTONE'."
fi

#!/usr/bin/env bash
#
# check-self-hosted-guard.sh — guard for self-hosted jobs (issue #352).
#
# The repository is public and the runner of the `houseflow-preview` LXC is persistent: the code of a
# fork PR must not run there. This script is a LINT against an honest contributor's mistake: on a fork
# `pull_request`, GitHub runs the workflow (and therefore this guard) in the PR's version, which a
# hostile fork can modify. The barrier against a hostile fork is the GitHub setting
# "Require approval for all outside collaborators" (see deploy/preview/README.md).
# The script fails if a workflow:
#
#   1. contains a self-hosted job (any `runs-on` that is not a GitHub-hosted runner:
#      `self-hosted`, `houseflow-preview`, a `${{ … }}` expression, …) while it is triggered
#      by something other than `pull_request`, `workflow_dispatch`, `schedule` or `push` —
#      in particular `pull_request_target`, `issue_comment`, `workflow_run`, which run in
#      the context of the base repository with permissions that the content of a PR can influence;
#   2. is triggered by `pull_request` and contains a self-hosted job whose `if:` does not carry
#      the same-repository condition `github.event.pull_request.head.repo.full_name == github.repository`
#      (evaluated by GitHub before the job is assigned to the runner).
#
# `schedule`, `workflow_dispatch` and `push` only exist on the repository itself, for people
# with write access: they do not require the same-repository condition.
#
# usage: check-self-hosted-guard.sh [workflow.yml ...]   (default: .github/workflows/*.yml)
# Dependencies: yq (mikefarah, v4) and jq — preinstalled on GitHub `ubuntu-*` runners.

set -euo pipefail

readonly SAME_REPO_CONDITION='github.event.pull_request.head.repo.full_name == github.repository'
readonly ALLOWED_TRIGGERS='["pull_request","workflow_dispatch","schedule","push"]'

for tool in yq jq; do
  command -v "$tool" >/dev/null 2>&1 || {
    echo "::error::$tool is required by $0" >&2
    exit 2
  }
done
yq --version | grep -q mikefarah || {
  echo "::error::yq (mikefarah, v4) is required by $0" >&2
  exit 2
}

if [ "$#" -gt 0 ]; then
  files=("$@")
else
  files=(.github/workflows/*.yml .github/workflows/*.yaml)
fi

# For one workflow, one line per violation. Outputs nothing if the workflow is compliant.
# shellcheck disable=SC2016 # jq program: the `$` belong to jq, not to the shell
violations_jq='
  def triggers: (.on) | if type == "string" then [.]
                        elif type == "array" then .
                        elif type == "object" then keys
                        else [] end;
  def labels: .["runs-on"] as $r
    | if $r == null then []
      elif ($r | type) == "string" then [$r]
      elif ($r | type) == "array" then $r
      elif ($r | type) == "object" then (([$r.labels] | flatten | map(select(. != null))) + (if $r.group then ["group:" + $r.group] else [] end))
      else [] end;
  def hosted: length > 0 and all(.[]; type == "string" and test("^(ubuntu|windows|macos)-[a-z0-9.-]+$"));
  def normalized: (. // "") | tostring | gsub("\\s+"; " ");

  . as $wf
  | ($wf | triggers) as $triggers
  | [ ($wf.jobs // {}) | to_entries[]
      | select(.value["runs-on"] != null and (.value | labels | hosted | not)) ]
  | if length == 0 then empty else
      . as $selfHosted
      | ($triggers - $allowed) as $forbidden
      | (if ($forbidden | length) > 0 then
           "a self-hosted job (" + ($selfHosted | map(.key) | join(", ")) + ") in a workflow triggered by "
           + ($forbidden | join(", ")) + ": only pull_request, workflow_dispatch, schedule and push are allowed"
         else empty end),
        (if ($triggers | index("pull_request")) != null then
           $selfHosted[]
           | select((.value["if"] | normalized | contains($cond)) | not)
           | "the self-hosted job \"" + .key + "\" does not carry the same-repository condition (if: … " + $cond + " …)"
         else empty end)
    end
'

status=0
checked=0
for file in "${files[@]}"; do
  [ -f "$file" ] || continue
  checked=$((checked + 1))
  json=$(yq -o=json '.' "$file")
  while IFS= read -r violation; do
    [ -n "$violation" ] || continue
    echo "::error file=$file::$violation"
    status=1
  done < <(jq -r --argjson allowed "$ALLOWED_TRIGGERS" --arg cond "$SAME_REPO_CONDITION" "$violations_jq" <<<"$json")
done

if [ "$status" -eq 0 ]; then
  echo "Self-hosted jobs guard: $checked compliant workflow(s)."
fi
exit "$status"

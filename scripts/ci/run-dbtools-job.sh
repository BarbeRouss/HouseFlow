#!/usr/bin/env bash
#
# run-dbtools-job.sh <job-name> <resource-group> [VAR=VALUE …]
#
# Starts a dbtools Container Apps Job and waits for the end of ITS execution.
# `az containerapp job start` returns as soon as the execution is accepted:
# without this wait, the workflow would go on to the smoke test while the database
# is not restored yet, and a failing job would go unnoticed.
#
# Exits with an error if the execution fails or exceeds DBTOOLS_JOB_TIMEOUT seconds.
#
# With DBTOOLS_LOG_WORKSPACE (customer id of the CAE's Log Analytics workspace), the
# lines written by the job are copied here once the execution has finished — success
# or failure. Without them, the workflow only showed a status, never what the job
# had done.
#
# Settings: DBTOOLS_JOB_TIMEOUT (900 s), DBTOOLS_JOB_POLL_INTERVAL (10 s),
#           DBTOOLS_LOG_WAIT (300 s), DBTOOLS_LOG_POLL (15 s).

set -euo pipefail

JOB_NAME="${1:-}"
RESOURCE_GROUP="${2:-}"
if [ -z "$JOB_NAME" ] || [ -z "$RESOURCE_GROUP" ]; then
  echo "usage: $0 <job-name> <resource-group> [VAR=VALUE …]" >&2
  exit 2
fi
shift 2

TIMEOUT="${DBTOOLS_JOB_TIMEOUT:-900}"
INTERVAL="${DBTOOLS_JOB_POLL_INTERVAL:-10}"
LOG_WORKSPACE="${DBTOOLS_LOG_WORKSPACE:-}"
LOG_WAIT="${DBTOOLS_LOG_WAIT:-300}"

# Possible last lines of `dbtools` (messages emitted by dbtools/dbtools, keep both in sync):
# normal end, restore already done, no dump, or error. As long as none is ingested, the output is incomplete.
readonly LOG_END='Done|already been restored|WARNING: no |\[dbtools\] ERROR'

# Copies the job logs from Log Analytics. Never blocking: a missing log must not
# make a successful execution fail.
print_job_logs() {
  local execution="$1" failed="${2:-}" query logs="" deadline
  if [ -z "$LOG_WORKSPACE" ]; then
    echo "Logs : az containerapp job logs show -n $JOB_NAME -g $RESOURCE_GROUP --execution $execution"
    return 0
  fi
  # The execution name is interpolated into KQL between apostrophes.
  [[ "$execution" =~ ^[A-Za-z0-9-]+$ ]] || return 0
  # Two tables: the console (what dbtools writes) and the system events
  # (image not found, container killed, exit code). A container that fails
  # before writing anything only shows up in the second one — without it, a
  # startup failure left no line here. `isfuzzy` tolerates a table
  # not yet created in a new workspace; `column_ifexists` absorbs the
  # columns specific to each.
  query="union isfuzzy=true ContainerAppConsoleLogs_CL, ContainerAppSystemLogs_CL
    | extend replica = strcat(column_ifexists('ContainerGroupName_s', ''), column_ifexists('ReplicaName_s', ''), column_ifexists('ExecutionName_s', ''))
    | where replica contains '$execution'
    | order by TimeGenerated asc
    | extend reason = column_ifexists('Reason_s', '')
    | project line = iff(isempty(reason), column_ifexists('Log_s', ''), strcat('[system] ', reason, ': ', column_ifexists('Log_s', '')))"

  az extension add --name log-analytics --upgrade --yes --only-show-errors -o none 2>/dev/null || true

  # Ingestion into Log Analytics takes one to a few minutes.
  local raw error="" previous=""
  deadline=$(($(date +%s) + LOG_WAIT))
  while :; do
    if raw=$(az monitor log-analytics query --workspace "$LOG_WORKSPACE" \
      --analytics-query "$query" -o json 2>&1); then
      logs=$(printf '%s' "$raw" | jq -r '.[].line' 2>/dev/null || true)
      error=""
    else
      error=$(printf '%s' "$raw" | tail -n 1)
    fi
    if printf '%s' "$logs" | grep -Eq "$LOG_END"; then
      break
    fi
    # A failed execution — a container that did not start, for example —
    # may never write the last dbtools line: we stop as soon as
    # what is ingested no longer changes. Not on a success, whose lines may
    # arrive in several batches.
    if [ -n "$failed" ] && [ -n "$logs" ] && [ "$logs" = "$previous" ]; then
      break
    fi
    previous="$logs"
    if [ "$(date +%s)" -ge "$deadline" ]; then
      echo "::warning::Logs of $execution incomplete after ${LOG_WAIT}s${error:+ — last error: $error}"
      break
    fi
    sleep "${DBTOOLS_LOG_POLL:-15}"
  done

  echo "::group::Logs of $JOB_NAME / $execution"
  printf '%s\n' "${logs:-(no line ingested)}"
  echo "::endgroup::"
  # The summary in the clear, outside the collapsed group: this is what people come looking for.
  printf '%s\n' "$logs" | grep -E "Imported|^\[system\]|$LOG_END" || true
}

az extension add --name containerapp --upgrade --yes --only-show-errors -o none 2>/dev/null || true

start_args=(--name "$JOB_NAME" --resource-group "$RESOURCE_GROUP" -o json)
if [ "$#" -gt 0 ]; then
  start_args+=(--env-vars "$@")
  echo "Starting $JOB_NAME in $RESOURCE_GROUP (env: $*)…"
else
  echo "Starting $JOB_NAME in $RESOURCE_GROUP…"
fi

started=$(az containerapp job start "${start_args[@]}")
execution_name=$(printf '%s' "$started" | jq -r '.name // empty')
if [ -z "$execution_name" ]; then
  echo "::error::Execution name not found in the response of 'az containerapp job start'"
  printf '%s\n' "$started"
  exit 1
fi
echo "Execution: $execution_name"

deadline=$(($(date +%s) + TIMEOUT))
while :; do
  status=$(az containerapp job execution show \
    --name "$JOB_NAME" --resource-group "$RESOURCE_GROUP" \
    --job-execution-name "$execution_name" \
    --query properties.status -o tsv 2>/dev/null || echo "")

  case "$status" in
  Succeeded)
    echo "$JOB_NAME / $execution_name : Succeeded"
    print_job_logs "$execution_name"
    exit 0
    ;;
  Failed | Degraded | Cancelled)
    echo "::error::$JOB_NAME / $execution_name : $status"
    print_job_logs "$execution_name" failed
    exit 1
    ;;
  "")
    # The execution may not be visible yet right after the start.
    echo "  … status unavailable, polling again"
    ;;
  *)
    echo "  … $status"
    ;;
  esac

  if [ "$(date +%s)" -ge "$deadline" ]; then
    echo "::error::$JOB_NAME / $execution_name: still '${status:-unknown}' after ${TIMEOUT}s"
    echo "Logs : az containerapp job logs show -n $JOB_NAME -g $RESOURCE_GROUP --execution $execution_name"
    exit 1
  fi
  sleep "$INTERVAL"
done

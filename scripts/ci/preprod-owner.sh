#!/usr/bin/env bash
#
# preprod-owner.sh <claim|state|require> <run-id> — who holds the preprod (#350)?
#
# The preprod has a STABLE NAME (`rg-houseflow-preprod`): two `pipeline.yml` runs can therefore
# target it at the same time (run A waits for the prod approval, run B arrives on `main` and takes over
# the environment). The `owner-run` tag of the resource group tells which run holds it: `preprod-infra`
# sets it first of all (a new environment gets it from Terraform, `owner_run`), and the following jobs
# as well as the destruction make sure it still carries their identifier. Without it, the destroy job
# of run A would destroy the preprod of run B when A's approval is superseded by B's.
#
#   claim    sets `owner-run=<run-id>` on the existing resource group (taking over a live environment)
#   state    prints `ours` (the tag equals <run-id>), `other` (another run holds it) or `absent`
#            (resource group not found, or being deleted); always exits 0
#   require  exits 1, with a message, unless the state is `ours`
#
# A window of a few seconds remains (A destroys exactly while B reads the tag): B then fails
# explicitly, and it is enough to rerun its job.

set -uo pipefail

mode="${1:-}"
run="${2:-}"
[[ "$mode" =~ ^(claim|state|require)$ && "$run" =~ ^[0-9]+$ ]] || {
  echo "usage: $0 <claim|state|require> <run-id>" >&2
  exit 64
}

rg="${PREPROD_RG:-rg-houseflow-preprod}"

state() {
  local info
  info=$(az group show --name "$rg" --query '{state: properties.provisioningState, owner: tags."owner-run"}' -o json 2>/dev/null) || {
    echo absent
    return
  }
  if [ -z "$info" ] || [ "$(jq -r '.state' <<<"$info")" = "Deleting" ]; then
    echo absent
  elif [ "$(jq -r '.owner // ""' <<<"$info")" = "$run" ]; then
    echo ours
  else
    echo other
  fi
}

case "$mode" in
  claim)
    az group update --name "$rg" --set "tags.owner-run=$run" -o none || {
      echo "::error::cannot set the owner-run tag on $rg"
      exit 1
    }
    echo "$rg now belongs to run $run."
    ;;
  state)
    state
    ;;
  require)
    current=$(state)
    if [ "$current" != "ours" ]; then
      case "$current" in
        absent) why="the resource group $rg no longer exists (deadline exceeded, or destroyed by another run)" ;;
        *) why="the preprod was taken over by a more recent run" ;;
      esac
      echo "::error::run $run: $why — this job must not continue."
      {
        echo "### Preprod: stopped"
        echo ""
        echo "$why. Nothing was deployed by this job; the run that holds the preprod carries on, or rerun this run if it is gone."
      } >>"${GITHUB_STEP_SUMMARY:-/dev/null}"
      exit 1
    fi
    ;;
esac

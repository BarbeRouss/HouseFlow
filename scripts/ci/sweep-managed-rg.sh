#!/usr/bin/env bash
#
# sweep-managed-rg.sh <environment> [timeout-seconds] — checks, after the preprod has been destroyed
# (#350, job `preprod-verify-cleanup` of pipeline.yml), that the managed resource group of its Container Apps
# Environment is gone, and deletes it otherwise.
#
#   sweep-managed-rg.sh preprod 1800
#
# `destroy-environment.sh` returns after an `az group delete --no-wait`. Azure removes the resource group
# `ME_cae-houseflow-<environment>_<rg>_<region>` together with the CAE, but a CAE whose deletion fails
# leaves it behind. The script therefore waits for the deletion of `rg-houseflow-<environment>` to finish
# (timeout, 1800 s by default), then deletes any remaining `ME_cae-houseflow-<environment>_*`. The name
# of the managed group is deterministic (`environment/container-env.tf`); the trailing `_` stops `prod`
# from targeting `prod-bis`.
#
# Exit codes: 0 nothing is left, 1 the resource group did not disappear within the timeout (the reaper
# will take over, `ttl` tag), 2 the deletion of a managed group was refused.

set -uo pipefail

name="${1:-}"
timeout="${2:-1800}"
[[ "$name" =~ ^[a-z0-9][a-z0-9-]*$ ]] || {
  echo "usage: $0 <environment> [timeout-seconds]" >&2
  exit 64
}

rg="rg-houseflow-$name"
deadline=$((SECONDS + timeout))
while [ "$(az group exists --name "$rg")" = "true" ]; do
  if [ "$SECONDS" -ge "$deadline" ]; then
    echo "::error::$rg still exists after ${timeout} s: the reaper will take over the deletion."
    exit 1
  fi
  sleep 15
done
echo "$rg deleted."

status=0
managed=$(az group list --query "[?starts_with(name, 'ME_cae-houseflow-${name}_')].name" -o tsv)
if [ -z "$managed" ]; then
  echo "No managed resource group to delete."
  exit 0
fi
for group in $managed; do
  echo "The managed resource group $group is still there: deletion requested."
  az group delete --name "$group" --yes --no-wait || {
    echo "::error::Failed to request the deletion of $group."
    status=2
  }
done
exit $status

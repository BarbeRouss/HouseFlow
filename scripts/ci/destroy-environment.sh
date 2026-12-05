#!/usr/bin/env bash
# Destroys a disposable environment: its DNS records at OVH, then its
# Azure resource group.
#
#   destroy-environment.sh <resource-group> [--dry-run]
#
# A single argument, because an environment describes itself: its tags
# carry everything needed to destroy it. The script therefore reads the truth where
# it lives — in Azure — and not in a Terraform state, which can be
# lost, locked or left half-written by an interrupted apply. This is
# exactly what makes this script usable by the reaper (reaper.yml) as well as
# by the end-of-run destruction of the preprod (pipeline.yml): both destruction paths
# call the same code and therefore cover the same scope.
#
# Before, they diverged: the cleanup ran a `terraform destroy` (complete
# but able to get stuck — observed at 30 min on the deletion of the PostgreSQL
# Entra administrators) and the reaper an `az group delete` (unkillable but
# blind to DNS, which does not live in a resource group). See #227.
#
# The order is not negotiable: DNS first. `az group delete --no-wait`
# returns immediately, and the tag that says what to delete disappears with
# the group.
#
# Exit codes, because the two failures do not have the same severity and the
# caller must be able to tell them apart without querying Azure — right after a
# `--no-wait`, the group still exists, in the "Deleting" state:
#   0  everything is gone
#   1  the resource group is being deleted, but the DNS resisted
#   2  the deletion of the resource group was refused (that is where the money is)
set -uo pipefail

RG=${1:?"usage: destroy-environment.sh <resource-group> [--dry-run]"}
DRY_RUN=false
[ "${2:-}" = "--dry-run" ] && DRY_RUN=true

OVH_ENDPOINT_HOST=${OVH_ENDPOINT_HOST:-eu.api.ovh.com}
DOMAIN=${DOMAIN:-houseflow.cloud}

fail=0

# ── What the environment says about itself ───────────
tags=$(az group show --name "$RG" --query tags -o json 2>/dev/null)
if [ -z "$tags" ] || [ "$tags" = "null" ]; then
  echo "::warning::$RG not found — nothing to destroy."
  exit 0
fi

# The tag is written by the Terraform that actually created the records
# (environment/main.tf). Its absence signals an environment older than #227:
# we report it, and still destroy the resource group — leaving billed compute
# for an orphan DNS record would be the wrong trade-off.
hosts=$(echo "$tags" | jq -r '.["dns-hosts"] // empty')
if [ -z "$hosts" ]; then
  echo "::warning::$RG has no dns-hosts tag: its DNS records will have to be removed by hand."
fi

# ── 1. The OVH records ───────────────────────────────
#
# Tolerant by design: an OVH API error must not prevent the deletion of the
# resource group, where the money is. We log, we carry on, and
# the non-zero exit code leaves the job red so that it is noticed.
ovh_api() {
  local method=$1 path=$2 body=${3:-}
  local ts sig
  ts=$(date +%s)
  sig="\$1\$$(printf '%s+%s+%s+https://%s/1.0%s+%s+%s' \
    "$OVH_APPLICATION_SECRET" "$OVH_CONSUMER_KEY" "$method" \
    "$OVH_ENDPOINT_HOST" "$path" "$body" "$ts" | sha1sum | cut -d' ' -f1)"
  curl -sS -X "$method" "https://$OVH_ENDPOINT_HOST/1.0$path" \
    -H "X-Ovh-Application: $OVH_APPLICATION_KEY" \
    -H "X-Ovh-Consumer: $OVH_CONSUMER_KEY" \
    -H "X-Ovh-Timestamp: $ts" \
    -H "X-Ovh-Signature: $sig" \
    -H "Content-Type: application/json" \
    ${body:+-d "$body"}
}

if [ -n "$hosts" ]; then
  deleted=0
  IFS=',' read -ra subdomains <<< "$hosts"
  for sub in "${subdomains[@]}"; do
    [ -z "$sub" ] && continue
    # Search by subdomain only, without filtering on the type: a host carries a
    # CNAME, and `asuid.*` a TXT. Querying by subdomain treats them
    # uniformly and survives a change of type.
    ids=$(ovh_api GET "/domain/zone/$DOMAIN/record?subDomain=$sub" | jq -r '.[]? // empty')
    if [ -z "$ids" ]; then
      echo "  $sub: no record."
      continue
    fi
    for id in $ids; do
      if [ "$DRY_RUN" = "true" ]; then
        echo "  $sub: dry run, record $id would be deleted."
        continue
      fi
      if ovh_api DELETE "/domain/zone/$DOMAIN/record/$id" >/dev/null; then
        echo "  $sub: record $id deleted."
        deleted=$((deleted + 1))
      else
        echo "::error::Failed to delete record $id ($sub)."
        fail=1
      fi
    done
  done

  # A record change is only visible after the zone is refreshed:
  # without this call, OVH keeps the deletions pending.
  if [ "$DRY_RUN" != "true" ] && [ "$deleted" -gt 0 ]; then
    if ovh_api POST "/domain/zone/$DOMAIN/refresh" >/dev/null; then
      echo "Zone $DOMAIN refreshed ($deleted record(s) deleted)."
    else
      echo "::error::Zone $DOMAIN not refreshed — the deletions remain pending."
      fail=1
    fi
  fi
fi

# ── 2. The resource group ────────────────────────────
if [ "$DRY_RUN" = "true" ]; then
  echo "Dry run: $RG would be deleted."
  exit $fail
fi

# `--no-wait`: Azure deletes the tree server-side, at its own pace and without
# Terraform's child-by-child ordering, which is precisely what got
# stuck. A late failure is not lost — the group keeps its expired `ttl` tag
# and the next reaper pass will pick it up.
if az group delete --name "$RG" --yes --no-wait; then
  echo "Deletion of $RG requested."
else
  echo "::error::Failed to request the deletion of $RG."
  exit 2
fi

exit $fail

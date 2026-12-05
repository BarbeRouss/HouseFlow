#!/usr/bin/env bash
#
# tf-plan-guard.sh <protected|dns> <plan.json>
#
# Guard on a serialized Terraform plan (`terraform show -json tfplan`),
# to be placed between `plan -out` and `apply tfplan`.
#
#   protected  Rejects a plan that destroys a resource of a protected type
#              (PostgreSQL server and its databases, Key Vault, VNet, subnet, CAE,
#              managed identities, Log Analytics workspace). An empty state, a
#              renamed resource or a forgotten `moved` would plan their
#              destruction: better a red apply than an erased database.
#
#   dns        Rejects a plan that deletes OVH records, unless the
#              [dns-allow-destroy] marker is in HEAD_COMMIT_MESSAGE or
#              ALLOW_DNS_DESTROY=true. The asuid.* TXT records carry the validation of
#              each custom domain: losing them breaks all the bindings.

set -euo pipefail

MODE="${1:-}"
PLAN_JSON="${2:-}"
if [ -z "$MODE" ] || [ -z "$PLAN_JSON" ]; then
  echo "usage: $0 <protected|dns> <plan.json>" >&2
  exit 2
fi
[ -f "$PLAN_JSON" ] || {
  echo "::error::plan JSON not found: $PLAN_JSON" >&2
  exit 1
}

case "$MODE" in
protected)
  PROTECTED='^azurerm_(container_app_environment|postgresql_flexible_server|postgresql_flexible_server_database|key_vault|virtual_network|subnet|user_assigned_identity|log_analytics_workspace)$'
  BAD=$(jq -r --arg re "$PROTECTED" \
    '.resource_changes[]? | select(.type | test($re)) | select(.change.actions | index("delete")) | .address' \
    "$PLAN_JSON")
  if [ -n "$BAD" ]; then
    echo "::error::Apply refused: the plan destroys a protected resource:"
    echo "$BAD"
    exit 1
  fi
  echo "Guard: no protected resource destroyed."
  ;;

dns)
  DESTROYED=$(jq -r \
    '.resource_changes[]? | select(.type == "ovh_domain_zone_record") | select(.change.actions | index("delete")) | .address' \
    "$PLAN_JSON")
  ALLOW="${ALLOW_DNS_DESTROY:-false}"
  case "${HEAD_COMMIT_MESSAGE:-}" in *"[dns-allow-destroy]"*) ALLOW=true ;; esac
  if [ -n "$DESTROYED" ] && [ "$ALLOW" != "true" ]; then
    echo "::error::Apply refused: the plan deletes DNS records. Mark the commit [dns-allow-destroy] or run with allow_dns_destroy if this is intended:"
    echo "$DESTROYED"
    exit 1
  fi
  if [ -n "$DESTROYED" ]; then
    echo "Deletion of DNS records explicitly allowed:"
    echo "$DESTROYED"
  else
    echo "Guard: no DNS record deleted."
  fi
  ;;

*)
  echo "::error::unknown mode: $MODE (protected|dns)" >&2
  exit 2
  ;;
esac

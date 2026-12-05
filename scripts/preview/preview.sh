#!/usr/bin/env bash
#
# preview.sh — PR previews on the homelab: one docker compose project `pr-<n>` per PR
# (deploy/preview/compose.yaml, issue #351). Made to run on the `houseflow-preview` LXC.
#
#   preview.sh up [--no-pull] [--reset] <id> [<dump>]   pulls the images, (re)deploys, restores the dump, waits for the API
#   preview.sh down <id>                     deletes the project: containers, volume, images, state
#   preview.sh ls                            the previews and the date of their last deployment
#   preview.sh reap <ttl_hours>              `down` of the previews older than the TTL, image purge
#
# `<id>`: the number of a PR (project `pr-<n>`) or `staging` (issue #411) — the permanent environment
# that follows `main`: project `staging`, https://staging.<zone> and https://api-staging.<zone>, images
# `…:staging`. Never reaped by `reap` nor by the closing of a PR (all of that only looks at `pr-*`);
# `up --reset staging <dump>` recreates its data from the dump on every deployment.
#
# No `docker build` here: the `ghcr.io/barberouss/houseflow-preview-{api,web,dbtools}:pr-<n>` images
# are built elsewhere and only pulled. `--no-pull` keeps the ones already present
# locally (manual test, fallback) — see deploy/preview/README.md.
#
# State: `$PREVIEW_ROOT/pr-<n>/` (`$PREVIEW_ROOT/staging/` for staging; default `$HOME/previews`)
#   .env          project secrets (PostgreSQL password, JWT key), 0600, generated on the first `up`
#   dump/         dump to restore, deleted after every `up` (and by dbtools after the restore)
#   last-deploy   date (UTC) of the last successful deployment
#
# Settings — environment variable, or a `KEY=value` line in `$PREVIEW_ROOT/preview.conf`:
#   PREVIEW_HOMELAB_PROXY   address (or CIDR network) of the homelab's Traefik, required for `up`:
#                           it is the second proxy whose X-Forwarded-For the API trusts
#   PREVIEW_NETWORK         external Docker network read by the LXC's Traefik (default: previews)
#   PREVIEW_DOMAIN          zone of the PR previews (default: pr.houseflow.cloud)
#   STAGING_DOMAIN          staging zone (default: houseflow.cloud: staging.<zone>, api-staging.<zone>)
#   IMAGE_TAG               image tag (default: pr-<n>, `staging` for staging)
#
# This script never prints nor logs the secrets.

set -euo pipefail
umask 077

readonly IMAGE_REPO="ghcr.io/barberouss/houseflow-preview"
readonly IMAGE_NAMES=(api web dbtools)
readonly WAIT_TIMEOUT_SECONDS=300

SCRIPT_DIR=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
readonly SCRIPT_DIR
readonly COMPOSE_FILE_PATH="${PREVIEW_COMPOSE_FILE:-$SCRIPT_DIR/../../deploy/preview/compose.yaml}"
readonly PREVIEW_ROOT="${PREVIEW_ROOT:-$HOME/previews}"

log() { printf '[preview] %s\n' "$*" >&2; }
die() {
  printf '[preview] ERROR: %s\n' "$*" >&2
  exit 1
}

# Value of a setting: environment, then preview.conf, then default. Read with grep and not
# `source`: a settings file must not be able to execute anything.
setting() {
  local key="$1" default="${2:-}" value="${!1:-}"
  if [ -z "$value" ] && [ -f "$PREVIEW_ROOT/preview.conf" ]; then
    value=$(grep -E "^${key}=" "$PREVIEW_ROOT/preview.conf" | tail -n 1 | cut -d= -f2- || true)
  fi
  printf '%s' "${value:-$default}"
}

require_tools() {
  local tool
  for tool in docker flock od; do
    command -v "$tool" >/dev/null 2>&1 || die "required command not found: $tool"
  done
}

readonly STAGING_ID="staging"

# LEGACY(#411): former name of staging ("recette"), accepted by `down` only, so that the first
# staging deployment destroys the old stack. To be removed later.
readonly LEGACY_RECETTE_ID="recette"

# `validate_id <id> [legacy]`: with `legacy`, the former identifier is also accepted (`down` only).
validate_id() {
  [[ "${1:-}" =~ ^([1-9][0-9]*|$STAGING_ID)$ ]] ||
    { [ "${2:-}" = "legacy" ] && [ "${1:-}" = "$LEGACY_RECETTE_ID" ]; } ||
    die "invalid identifier: '${1:-}' (PR number, positive integer, or '$STAGING_ID')"
}

# The permanent environments (staging, and the former name until its removal) are not under `pr-*`.
is_permanent() { [ "$1" = "$STAGING_ID" ] || [ "$1" = "$LEGACY_RECETTE_ID" ]; }

# DNS zone per identifier: staging under `houseflow.cloud` (a single level, like preprod), the PR
# previews under `pr.houseflow.cloud`. Settings: STAGING_DOMAIN, PREVIEW_DOMAIN.
zone_of() {
  if [ "$1" = "$STAGING_ID" ]; then
    setting STAGING_DOMAIN houseflow.cloud
  else
    setting PREVIEW_DOMAIN pr.houseflow.cloud
  fi
}

# Compose project: `pr-<n>` for a PR, `staging` for staging. Staging is deliberately
# not under `pr-*`: the reaper, the closing of a PR and `reap` can never see it.
project_name() {
  if is_permanent "$1"; then printf '%s' "$1"; else printf 'pr-%s' "$1"; fi
}

state_dir() { printf '%s/%s' "$PREVIEW_ROOT" "$(project_name "$1")"; }

default_image_tag() {
  if is_permanent "$1"; then printf '%s' "$1"; else printf 'pr-%s' "$1"; fi
}

# 1: `up --reset`, the database is recreated from the dump even if it already was.
FORCE_RESTORE=0

# A single `up` / `down` / `reap` at a time on the machine: a reap must not destroy a
# preview being deployed.
acquire_lock() {
  mkdir -p "$PREVIEW_ROOT"
  exec 9>"$PREVIEW_ROOT/.lock"
  flock -w 900 9 || die "lock $PREVIEW_ROOT/.lock unavailable after 15 minutes"
}

# The compose project (`pr-<n>` or `staging`). The compose file variables are set here; the secrets
# come from the project's .env (--env-file), never from the command line. Without a .env (project already
# deleted, idempotent `down`), dummy values are enough to interpolate the file.
compose() {
  local n="$1"
  shift
  local dir secrets=() env_args=()
  dir=$(state_dir "$n")
  if [ -f "$dir/.env" ]; then
    env_args=(--env-file "$dir/.env")
  else
    secrets=(POSTGRES_PASSWORD=unused JWT_KEY=unused)
  fi
  env \
    "${secrets[@]+"${secrets[@]}"}" \
    PR_NUMBER="$n" \
    IMAGE_TAG="${IMAGE_TAG:-$(default_image_tag "$n")}" \
    PREVIEW_FORCE_RESTORE="$([ "$FORCE_RESTORE" -eq 1 ] && echo true || echo false)" \
    PREVIEW_NETWORK="$(setting PREVIEW_NETWORK previews)" \
    PREVIEW_DOMAIN="$(zone_of "$n")" \
    PREVIEW_DUMP_DIR="$dir/dump" \
    PREVIEW_PROXY_NETWORKS="${PREVIEW_PROXY_NETWORKS:-unused}" \
    docker compose -p "$(project_name "$n")" -f "$COMPOSE_FILE_PATH" "${env_args[@]+"${env_args[@]}"}" "$@"
}

generate_secret() { od -An -tx1 -N32 /dev/urandom | tr -d ' \n'; }

# Generated once: a following `up` keeps the same database (its password is the volume's)
# and the same sessions.
ensure_secrets() {
  local env_file="$1/.env" tmp
  [ ! -f "$env_file" ] || return 0
  log "Generating the project secrets."
  tmp=$(mktemp "$1/.env.XXXXXX")
  {
    printf 'POSTGRES_PASSWORD=%s\n' "$(generate_secret)"
    printf 'JWT_KEY=%s\n' "$(generate_secret)"
  } >"$tmp"
  chmod 0600 "$tmp"
  mv "$tmp" "$env_file"
}

# Networks whose X-Forwarded-* the API trusts: the subnet of the external Docker network (where the
# LXC's Traefik comes from) and the homelab's Traefik (the hop before it in the chain).
proxy_networks() {
  local network="$1" homelab subnets
  homelab=$(setting PREVIEW_HOMELAB_PROXY)
  [ -n "$homelab" ] ||
    die "PREVIEW_HOMELAB_PROXY missing: address of the homelab's Traefik, needed for the API to know the client's real IP (environment variable or $PREVIEW_ROOT/preview.conf)"
  [[ "$homelab" =~ ^[0-9A-Fa-f:./,]+$ ]] || die "invalid PREVIEW_HOMELAB_PROXY: '$homelab'"

  subnets=$(docker network inspect "$network" --format '{{range .IPAM.Config}}{{.Subnet}},{{end}}' 2>/dev/null) ||
    die "Docker network '$network' not found: it is created once with the LXC (deploy/preview/README.md)"
  [ -n "$subnets" ] || die "the Docker network '$network' has no subnet"
  printf '%s%s' "$subnets" "$homelab"
}

diagnose() {
  local n="$1"
  log "The deployment failed. Project state:"
  compose "$n" ps -a >&2 || true
  log "Last lines of the relevant services:"
  compose "$n" logs --no-color --tail 40 restore migrate api >&2 || true
  compose "$n" logs --no-color --tail 8 postgres >&2 || true
}

cmd_up() {
  local pull=1 reset=0 n="" dump="" arg
  local positional=()
  for arg in "$@"; do
    case "$arg" in
    --no-pull) pull=0 ;;
    --reset) reset=1 ;;
    -*) die "unknown option: $arg" ;;
    *) positional+=("$arg") ;;
    esac
  done
  n="${positional[0]:-}"
  dump="${positional[1]:-}"
  [ "${#positional[@]}" -le 2 ] || die "too many arguments"
  validate_id "$n"
  [ -z "$dump" ] || [ -f "$dump" ] || die "dump not found: $dump"
  # Before any pull and any stop: a missing dump must never replace the staging that is serving
  # with a database without data, nor let anyone believe it was recreated.
  if [ "$reset" -eq 1 ]; then
    [ -n "$dump" ] || die "--reset requires a dump"
    [ -s "$dump" ] || die "--reset: dump empty or unreadable: $dump"
    FORCE_RESTORE=1
  fi

  local project tag
  project=$(project_name "$n")
  tag="${IMAGE_TAG:-$(default_image_tag "$n")}"

  local network dir
  network=$(setting PREVIEW_NETWORK previews)
  dir=$(state_dir "$n")
  PREVIEW_PROXY_NETWORKS=$(proxy_networks "$network")
  export PREVIEW_PROXY_NETWORKS

  mkdir -p "$dir/dump"
  ensure_secrets "$dir"
  # Copy, not move: the caller's file stays theirs (the workflow deletes it).
  # The copy is deleted by dbtools after the restore, and here anyway.
  rm -f "$dir/dump/latest.dump"
  if [ -n "$dump" ]; then
    install -m 0600 "$dump" "$dir/dump/latest.dump"
  else
    log "No dump: if the database has not already been restored, it keeps its demo data."
  fi

  if [ "$pull" -eq 1 ]; then
    log "Pulling the images ($tag)…"
    compose "$n" pull --quiet || {
      rm -f "$dir/dump/latest.dump"
      die "pull impossible — images missing from GHCR? For images already present locally: --no-pull"
    }
  fi

  # The images have just been pulled: no further pull. With --no-pull, we keep the ones that
  # are already there and only the missing images (PostgreSQL, the first time) are pulled.
  # Never a build.
  local pull_policy=never
  [ "$pull" -eq 1 ] || pull_policy=missing

  # `--reset`: everything is recreated, so that `restore` (which clears then reloads the database) is
  # sure to run, even if the images have not changed. The PostgreSQL volume is kept: the restore
  # is a single transaction, an unreadable dump leaves the old database in place.
  local up_args=(-d --pull "$pull_policy" --remove-orphans --wait --wait-timeout "$WAIT_TIMEOUT_SECONDS")
  [ "$reset" -eq 0 ] || up_args+=(--force-recreate)

  log "Starting $project (waiting for the API, $WAIT_TIMEOUT_SECONDS s at most)…"
  if ! compose "$n" up "${up_args[@]}" >&2; then
    diagnose "$n"
    rm -f "$dir/dump/latest.dump"
    exit 1
  fi
  rm -f "$dir/dump/latest.dump"

  date -u +%Y-%m-%dT%H:%M:%SZ >"$dir/last-deploy"
  local domain
  domain=$(zone_of "$n")
  log "$project deployed: https://$n.$domain (API: https://api-$n.$domain)"
}

cmd_down() {
  local n="${1:-}" name image dir
  validate_id "$n" legacy
  dir=$(state_dir "$n")
  log "Deleting $(project_name "$n")…"
  # `down` of a missing project is not an error: the command is idempotent.
  compose "$n" down -v --remove-orphans >&2
  for name in "${IMAGE_NAMES[@]}"; do
    image="$IMAGE_REPO-$name:$(default_image_tag "$n")"
    docker image rm "$image" >/dev/null 2>&1 || true
  done
  rm -rf "$dir"
  log "$(project_name "$n") deleted."
}

# Date of the last deployment (epoch): the state file, failing that the directory date
# (first deployment that did not complete).
last_deploy_epoch() {
  local dir="$1" stamp=""
  [ ! -f "$dir/last-deploy" ] || stamp=$(cat "$dir/last-deploy")
  date -d "$stamp" +%s 2>/dev/null || stat -c %Y "$dir"
}

cmd_ls() {
  local dir n stamp running found=0
  for dir in "$PREVIEW_ROOT"/pr-*/; do
    [ -d "$dir" ] || continue
    dir="${dir%/}"
    n="${dir##*/pr-}"
    stamp="-"
    [ ! -f "$dir/last-deploy" ] || stamp=$(cat "$dir/last-deploy")
    running=$(docker ps -q --filter "label=com.docker.compose.project=pr-$n" | wc -l | tr -d ' ')
    printf 'pr-%s\t%s\t%s container(s) running\n' "$n" "$stamp" "$running"
    found=1
  done
  # Staging: permanent, never under `pr-*` (the consumers of `ls` filter on `pr-`).
  if [ -d "$PREVIEW_ROOT/$STAGING_ID" ]; then
    stamp="-"
    [ ! -f "$PREVIEW_ROOT/$STAGING_ID/last-deploy" ] || stamp=$(cat "$PREVIEW_ROOT/$STAGING_ID/last-deploy")
    running=$(docker ps -q --filter "label=com.docker.compose.project=$STAGING_ID" | wc -l | tr -d ' ')
    printf '%s\t%s\t%s container(s) running (permanent)\n' "$STAGING_ID" "$stamp" "$running"
    found=1
  fi
  [ "$found" -eq 1 ] || log "No preview."
}

# The `houseflow-preview-*` images that no container uses any more (tags of closed PRs, versions
# replaced by a `pull`): without this, the LXC's disk would only grow.
prune_images() {
  local ref
  while read -r ref; do
    case "$ref" in '' | *:'<none>') continue ;; esac
    [ -z "$(docker ps -aq --filter "ancestor=$ref")" ] || continue
    docker image rm "$ref" >/dev/null 2>&1 && log "Image deleted: $ref"
  done < <(docker image ls --format '{{.Repository}}:{{.Tag}}' --filter "reference=$IMAGE_REPO-*")
  # Layers of the tags replaced by a `pull`, now anonymous.
  docker image prune -f >/dev/null
}

cmd_reap() {
  local ttl_hours="${1:-}" dir n now age_limit last
  [[ "$ttl_hours" =~ ^[0-9]+$ ]] || die "usage: preview.sh reap <ttl_hours> (integer)"
  now=$(date +%s)
  age_limit=$((ttl_hours * 3600))
  for dir in "$PREVIEW_ROOT"/pr-*/; do
    [ -d "$dir" ] || continue
    dir="${dir%/}"
    n="${dir##*/pr-}"
    [[ "$n" =~ ^[1-9][0-9]*$ ]] || continue
    last=$(last_deploy_epoch "$dir")
    if [ $((now - last)) -gt "$age_limit" ]; then
      log "pr-$n: last deployment more than $ttl_hours h ago."
      cmd_down "$n"
    fi
  done
  prune_images
}

usage() {
  cat >&2 <<'USAGE'
usage: preview.sh <command>

  up [--no-pull] [--reset] <id> [<dump>]
                                deploys the preview of PR <id> (or staging: id "staging"); images pulled
                                from GHCR, local dump to restore; --reset recreates the database from the dump (requires a dump)
  down <id>                     deletes the preview of PR <id> (or staging, by hand only; "recette": former stack, LEGACY(#411))
  ls                            lists the previews and staging
  reap <ttl_hours>              deletes the previews older than the TTL, purges the unused images

Settings: PREVIEW_ROOT, PREVIEW_HOMELAB_PROXY, PREVIEW_NETWORK, PREVIEW_DOMAIN, STAGING_DOMAIN, IMAGE_TAG
(see the script header and deploy/preview/README.md).
USAGE
}

main() {
  local command="${1:-}"
  [ "$#" -eq 0 ] || shift
  case "$command" in
  up | down | reap)
    require_tools
    acquire_lock
    "cmd_$command" "$@"
    ;;
  ls)
    require_tools
    cmd_ls
    ;;
  -h | --help | help) usage ;;
  "")
    usage
    exit 2
    ;;
  *)
    usage
    die "unknown command: '$command'"
    ;;
  esac
}

main "$@"

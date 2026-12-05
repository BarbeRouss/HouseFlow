#!/usr/bin/env bash
#
# verify.sh — une preview (ou staging) répond-elle vraiment ? (issues #352, #411)
#
#   verify.sh <id>      <id> : numéro de PR, ou `staging`
#
# Interroge le Traefik LOCAL de la LXC par le nom d'hôte public, exactement comme le fera le Traefik
# du homelab : sans cette vérification, un déploiement « réussi » pourrait ne rien servir.
#   - le front (`/`) et l'API (`/health`) répondent 200 (réessais : 2 minutes au plus) ;
#   - `appsettings.json` du front pointe sur l'API de CET environnement ;
#   - CORS : une requête préalable (OPTIONS) venant du front est autorisée, avec cookies — sans quoi
#     la connexion échoue dans le navigateur alors que tout répond 200.
# Échoue (code 1) au premier écart, en les listant tous. Réglage : PREVIEW_ZONE (défaut : houseflow.cloud pour staging, pr.houseflow.cloud pour une PR).

set -euo pipefail

id="${1:-}"
[[ "$id" =~ ^([1-9][0-9]*|staging)$ ]] || {
  echo "usage : verify.sh <numéro de PR | staging>" >&2
  exit 2
}
default_zone="pr.houseflow.cloud"
[ "$id" != "staging" ] || default_zone="houseflow.cloud"
zone="${PREVIEW_ZONE:-$default_zone}"
front="$id.$zone"
api="api-$id.$zone"
project="pr-$id"
[ "$id" != "staging" ] || project="staging"

code() { curl -sS -o /dev/null -w '%{http_code}' --max-time 10 -H "Host: $1" "http://localhost$2" 2>/dev/null || true; }

wait_for() {
  local host="$1" path="$2" got=""
  for _ in $(seq 1 24); do
    got=$(code "$host" "$path")
    [ "$got" = "200" ] && {
      echo "OK  http://$host$path → 200"
      return 0
    }
    sleep 5
  done
  echo "::error::http://$host$path (via le Traefik local) répond « ${got:-aucune réponse} », attendu 200"
  return 1
}

fail=0
wait_for "$front" "/" || fail=1
wait_for "$api" "/health" || fail=1

# Le front doit pointer sur l'API de CET environnement (configuration posée au démarrage).
if config=$(curl -fsS --max-time 10 -H "Host: $front" "http://localhost/appsettings.json"); then
  echo "appsettings.json : $config"
  jq -e --arg u "https://$api" '.ApiBaseUrl == $u' <<<"$config" >/dev/null ||
    {
      echo "::error::le front ne pointe pas sur https://$api"
      fail=1
    }
else
  echo "::error::http://$front/appsettings.json ne répond pas"
  fail=1
fi

# CORS : requête préalable d'un navigateur sur le front, vers l'API.
origin="https://$front"
if headers=$(curl -sS -D - -o /dev/null --max-time 10 -X OPTIONS -H "Host: $api" \
  -H "Origin: $origin" -H "Access-Control-Request-Method: GET" -H "Access-Control-Request-Headers: authorization" \
  "http://localhost/health"); then
  allow_origin=$(grep -i '^access-control-allow-origin:' <<<"$headers" | head -n 1 | cut -d' ' -f2- | tr -d '\r')
  allow_credentials=$(grep -i '^access-control-allow-credentials:' <<<"$headers" | head -n 1 | cut -d' ' -f2- | tr -d '\r')
  if [ "$allow_origin" = "$origin" ] && [ "${allow_credentials,,}" = "true" ]; then
    echo "OK  CORS : $origin autorisée, avec cookies"
  else
    echo "::error::CORS : Access-Control-Allow-Origin « ${allow_origin:-absent} » (attendu $origin), Access-Control-Allow-Credentials « ${allow_credentials:-absent} » (attendu true)"
    fail=1
  fi
else
  echo "::error::CORS : la requête OPTIONS sur http://$api n'a pas abouti"
  fail=1
fi

if [ "$fail" -ne 0 ]; then
  docker compose -p "$project" ps -a || true
  exit 1
fi

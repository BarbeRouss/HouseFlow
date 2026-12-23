#!/usr/bin/env bash
# Installe (ou met à jour, sans doublon) la tâche planifiée Hermes de l'alerte prod (#505).
#
#   scripts/ops/install-hangfire-alert.sh                 installe la tâche nominale (profil dev)
#   scripts/ops/install-hangfire-alert.sh --uninstall     la supprime (laisse le fichier d'état)
#   scripts/ops/install-hangfire-alert.sh --test <url>    tâche d'essai "-test" : sonde <url> (en échec
#                                                         pour tester), toutes les minutes, fenêtres courtes,
#                                                         état séparé ; ré-exécuter avec une autre URL pour
#                                                         tester le "rétabli" ; supprimer avec
#                                                         --uninstall --test (sans URL)
# Documentation : docs/operations/hangfire-alert.md
set -euo pipefail

PROFILE="${HF_ALERT_PROFILE:-dev}"
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
HERMES_HOME_DIR="${HOME}/.hermes/profiles/${PROFILE}"
SCRIPTS_DIR="${HERMES_HOME_DIR}/scripts"
NOMINAL_URL="https://api.houseflow.cloud/health"

uninstall=0 test_url=""
while [ $# -gt 0 ]; do
  case "$1" in
    --uninstall) uninstall=1 ;;
    --test) shift; test_url="${1:-}"; [ -n "$test_url" ] || test_url="-" ;;
    *) echo "argument inconnu : $1" >&2; exit 2 ;;
  esac
  shift
done

if [ "$test_url" = "-" ] && [ "$uninstall" = 0 ]; then echo "--test attend une URL" >&2; exit 2; fi
if [ -n "$test_url" ]; then
  JOB_NAME="houseflow-health-alert-test"
  STATE_DIR="${HOME}/.local/state/houseflow-test"
  SCHEDULE="every 1m"
  MONITOR_SCRIPT="hangfire_probe_test.sh"
  PROBE_URL="$test_url"
else
  JOB_NAME="houseflow-health-alert"
  STATE_DIR="${HOME}/.local/state/houseflow"
  SCHEDULE="every 5m"
  MONITOR_SCRIPT="hangfire_probe.py"
  PROBE_URL="$NOMINAL_URL"
fi

hermes_cron() { hermes --profile "$PROFILE" cron "$@"; }

job_id() {  # identifiant de la tâche portant exactement ce nom, vide si absente
  hermes_cron list --all | python3 -c '
import re, sys
name = sys.argv[1]
text = sys.stdin.read()
# chaque tâche : une ligne "<id> [..." suivie de "Name: <nom>"
for m in re.finditer(r"([0-9a-f]{8,})\b[^\n]*\n(?:[^\n]*\n){0,4}?\s*Name:\s*(\S.*)", text):
    if m.group(2).strip() == name:
        print(m.group(1)); break
' "$JOB_NAME"
}

existing="$(job_id)"

if [ "$uninstall" = 1 ]; then
  if [ -n "$existing" ]; then hermes_cron remove "$existing"; else echo "Tâche $JOB_NAME absente."; fi
  [ "$JOB_NAME" = "houseflow-health-alert-test" ] && rm -f "${SCRIPTS_DIR}/hangfire_probe_test.sh"
  exit 0
fi

# Canal Discord #houseflow : lu dans la configuration du profil (identifiant public, pas un secret).
channel="${HF_ALERT_CHANNEL:-$(grep -E '^DISCORD_HOME_CHANNEL=' "${HERMES_HOME_DIR}/.env" | head -n1 | cut -d= -f2- | tr -d '"'"'"' ')}"
[ -n "$channel" ] || { echo "Canal Discord introuvable (DISCORD_HOME_CHANNEL ou HF_ALERT_CHANNEL)." >&2; exit 1; }

# Copie (pas de lien) : la tâche ne doit pas dépendre de la branche checkout du clone de dev.
mkdir -p "$SCRIPTS_DIR" "$STATE_DIR"
install -m 0755 "${HERE}/hangfire_probe.py" "${SCRIPTS_DIR}/hangfire_probe.py"
if [ -n "$test_url" ]; then
  cat > "${SCRIPTS_DIR}/hangfire_probe_test.sh" <<EOF
#!/usr/bin/env bash
# Généré par install-hangfire-alert.sh --test : sonde d'essai, jamais la prod.
export HF_PROBE_URL='${test_url}' HF_PROBE_STATE_DIR='${STATE_DIR}'
export HF_PROBE_HEARTBEAT_URL=   # l'essai ne ping jamais le vrai battement de cœur (#592)
export HF_PROBE_WINDOW_MIN=5 HF_PROBE_MIN_SAMPLES=2 HF_PROBE_RECOVERY_MIN=2 HF_PROBE_RECOVERY_SAMPLES=1
exec python3 '${SCRIPTS_DIR}/hangfire_probe.py'
EOF
  chmod 0755 "${SCRIPTS_DIR}/hangfire_probe_test.sh"
fi

prompt="$(sed -e "s#__STATE_DIR__#${STATE_DIR}#g" -e "s#__PROBE_URL__#${PROBE_URL}#g" "${HERE}/hangfire-alert-prompt.md")"

if [ -n "$existing" ]; then
  hermes_cron edit "$existing" --name "$JOB_NAME" --schedule "$SCHEDULE" --prompt "$prompt" \
    --monitor-script "$MONITOR_SCRIPT" --catch-up off \
    --deliver "discord:${channel}" --failure-deliver local
  echo "Tâche $JOB_NAME mise à jour ($existing)."
else
  hermes_cron create "$SCHEDULE" "$prompt" --name "$JOB_NAME" \
    --monitor-script "$MONITOR_SCRIPT" --catch-up off \
    --deliver "discord:${channel}" --failure-deliver local
  echo "Tâche $JOB_NAME créée."
fi

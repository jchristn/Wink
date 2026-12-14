#!/bin/bash
# Factory reset of the relay. DESTRUCTIVE: deletes every registered server, device, push record, audit record, log, and the
# monitoring data, and starts again. Every Wink server must register again, and every phone must register again with it.
#
# Usage: ./reset.sh [--settings] [-y]
#   --settings   also delete data/relay.json, so the relay starts with the default settings
#   -y           do not ask
#
# The relay's image deletes the files, so this reaches only the data and logs folders in compose.yaml. Other files in those
# folders, .env, and Caddy's certificates are kept.
set -euo pipefail
settings=""
ask=1
for argument in "$@"; do
  case "$argument" in
    --settings) settings="--settings" ;;
    -y|--yes) ask=0 ;;
    *) echo "Usage: $0 [--settings] [-y]"; exit 1 ;;
  esac
done
cd "$(dirname "${BASH_SOURCE[0]}")/.."
if [ "$ask" = 1 ]; then
  echo "This deletes ALL registered servers, devices, push records, audit records, and logs. It cannot be undone."
  if [ -n "$settings" ]; then echo "Your settings (data/relay.json) are deleted too."; else echo "Your settings (data/relay.json) are kept."; fi
  read -r -p "Type RESET to continue: " answer || answer=""
  if [ "$answer" != "RESET" ]; then echo "Cancelled."; exit 1; fi
fi
docker compose --profile telemetry down --remove-orphans
docker volume rm -f wink-relay_prometheus wink-relay_tempo wink-relay_grafana > /dev/null
docker compose run --rm --no-deps -T wink-relay factory-reset ${settings:+"$settings"}
docker compose up -d
echo "Reset complete. Check it with: curl -fsS https://<RELAY_DOMAIN>/v1.0/api/health"

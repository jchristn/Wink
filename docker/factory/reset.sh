#!/bin/bash
# Factory reset. DESTRUCTIVE: deletes all video, clips, cameras, users, events, logs, and monitoring data, and starts again.
#
# Usage: ./reset.sh [--settings] [-y]
#   --settings   also delete data/wink.json, so Wink starts with the default settings
#   -y           do not ask
#
# The server's image deletes the files, so this reaches only the data, media, and logs folders in compose.yaml. Other files
# in those folders are kept.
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
  echo "This deletes ALL video, clips, cameras, users, events, and logs. It cannot be undone."
  if [ -n "$settings" ]; then echo "Your settings (data/wink.json) are deleted too."; else echo "Your settings (data/wink.json) are kept."; fi
  read -r -p "Type RESET to continue: " answer || answer=""
  if [ "$answer" != "RESET" ]; then echo "Cancelled."; exit 1; fi
fi
docker compose --profile telemetry down --volumes --remove-orphans
docker compose run --rm --no-deps -T wink-server factory-reset ${settings:+"$settings"}
docker compose up -d
echo "Reset complete. Open http://127.0.0.1:8801 and sign in as admin@wink with the password: password"
echo "If .env sets WINK_ADMIN_EMAIL or WINK_ADMIN_PASSWORD, use those."

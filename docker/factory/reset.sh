#!/bin/bash
# Factory reset. DESTRUCTIVE: deletes every recording, event, camera, user, setting, log, and metric.
# Usage: ./reset.sh [-y]    (-y skips the question)
set -euo pipefail
compose="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)/compose.yaml"
if [ "${1:-}" != "-y" ]; then
  echo "This deletes ALL recordings, cameras, users, settings, and logs. It cannot be undone."
  read -r -p "Continue? (y/N): " answer
  case "$answer" in y|Y) ;; *) echo "Cancelled."; exit 0 ;; esac
fi
docker compose -f "$compose" down --volumes --remove-orphans
docker compose -f "$compose" up -d
echo "Reset complete. Dashboard: http://127.0.0.1:8801"
echo "New administrator password: docker compose -f \"$compose\" exec wink-server cat data/initial-admin.txt"

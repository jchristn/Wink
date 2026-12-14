#!/usr/bin/env bash
# Adds the demo cameras to the demo Wink, and puts back any that were deleted. Run it from this folder after
# "docker compose up -d". The account is the one in .env (WINK_ADMIN_EMAIL, WINK_ADMIN_PASSWORD), or admin@wink with
# the password "password".
set -euo pipefail
cd "$(dirname "$0")"
[ -f .env ] && set -a && . ./.env && set +a
SERVER="http://127.0.0.1:8810"
EMAIL="${WINK_ADMIN_EMAIL:-admin@wink}"
PASSWORD="${WINK_ADMIN_PASSWORD:-password}"

echo "Waiting for the demo server"
for _ in $(seq 1 60); do curl -fsS "$SERVER/v1.0/api/health" >/dev/null 2>&1 && break; sleep 2; done

TOKEN=$(curl -fsS -X POST "$SERVER/v1.0/token" -H 'Content-Type: application/json' \
  -d "$(python3 -c 'import json,sys; print(json.dumps({"Email": sys.argv[1], "Password": sys.argv[2]}))' "$EMAIL" "$PASSWORD")" |
  python3 -c 'import json,sys; print(json.load(sys.stdin)["Token"])')
# The demo has no real cameras to find, and on a rented server the network around it is not yours to search. The demo's
# own network is named, so that the apps do not ask which network the cameras are on.
NETWORK=$(docker network inspect winkdemo_default --format '{{range .IPAM.Config}}{{.Subnet}}{{end}}' 2>/dev/null | sed -E 's#^([0-9]+\.[0-9]+\.[0-9]+)\..*#\1.0/24#')
curl -fsS "$SERVER/v1.0/settings" -H "Authorization: Bearer $TOKEN" |
  python3 -c 'import json,sys; s=json.load(sys.stdin)["Settings"]; n=sys.argv[1]; s["Discovery"].update({"Enable": False, "ScanAddresses": False, "LearnFromRequests": False, "Subnets": [n] if n else []}); print(json.dumps(s))' "$NETWORK" |
  curl -fsS -X PUT "$SERVER/v1.0/settings" -H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json' --data-binary @- >/dev/null
echo "Camera search is off"

EXISTING=$(curl -fsS "$SERVER/api/v1/cameras?maxResults=1000" -H "Authorization: Bearer $TOKEN")

add() {
  local name="$1" path="$2" mode="$3"
  if printf '%s' "$EXISTING" | python3 -c 'import json,sys; d=json.load(sys.stdin); items=d.get("Objects", d) if isinstance(d, dict) else d; sys.exit(0 if any(c.get("Name")==sys.argv[1] for c in items) else 1)' "$name"; then
    echo "Already there: $name"
    return
  fi
  curl -fsS -X POST "$SERVER/api/v1/cameras" -H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json' \
    -d "{\"Name\":\"$name\",\"MainStreamUrl\":\"rtsp://winkdemo-rtsp:8554/$path\",\"RecordingMode\":\"$mode\",\"MotionEnabled\":true,\"Active\":true}" >/dev/null
  echo "Added: $name"
}

add "Front door" front-door Continuous
add "Driveway" driveway Continuous
add "Backyard" backyard Continuous
add "Garage" garage Motion
echo "Done. Open http://127.0.0.1:8811"

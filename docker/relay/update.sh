#!/bin/bash
# Pull the images named in compose.yaml and recreate the stack. The database, settings, and certificates are kept.
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")"
docker compose pull
docker compose down
docker compose up -d
docker ps -a

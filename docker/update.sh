#!/bin/bash
# Pull the latest images and recreate the stack. Recordings, the database, and settings are kept.
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")"
docker compose pull
docker compose down
docker compose up -d
docker ps -a

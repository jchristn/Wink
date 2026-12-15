#!/usr/bin/env bash
set -euo pipefail

if [ -z "${1:-}" ]; then
    echo "Usage: build-all.sh <tag>"
    echo "Example: build-all.sh v0.2.0"
    exit 1
fi

TAG="$1"
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

echo "=== Building Wink server image ==="
"${SCRIPT_DIR}/build-server.sh" "$TAG"

echo "=== Building Wink relay image ==="
"${SCRIPT_DIR}/build-relay.sh" "$TAG"

echo "=== Building Wink dashboard image ==="
"${SCRIPT_DIR}/build-dashboard.sh" "$TAG"

echo "=== All images built for ${TAG} and latest, pushed to Docker Hub, and pulled locally ==="

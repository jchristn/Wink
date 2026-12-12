#!/bin/bash
# Build and push the Wink server image for amd64 and arm64. Usage: ./build-server.sh v0.1.0
set -euo pipefail
[ -n "${1:-}" ] || { echo "Usage: $0 TAG"; exit 1; }
cd "$(dirname "${BASH_SOURCE[0]}")"
docker buildx build --platform linux/amd64,linux/arm64/v8 --tag "jchristn77/wink-server:$1" --tag jchristn77/wink-server:latest --push -f src/Wink.Server/Dockerfile .

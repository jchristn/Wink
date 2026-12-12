#!/bin/bash
# Build and push the Wink dashboard image for amd64 and arm64. Usage: ./build-dashboard.sh v0.1.0
set -euo pipefail
[ -n "${1:-}" ] || { echo "Usage: $0 TAG"; exit 1; }
cd "$(dirname "${BASH_SOURCE[0]}")"
docker buildx build --platform linux/amd64,linux/arm64/v8 --tag "jchristn77/wink-dashboard:$1" --tag jchristn77/wink-dashboard:latest --push dashboard

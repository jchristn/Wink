#!/usr/bin/env bash
# Builds the relay image from this working tree, under the tag that docker/relay/compose.yaml ships, and starts the
# isolated bench stack (benchmarks/docker/compose.yaml): the relay and the deterministic Expo stub on 127.0.0.1:399xx.
#
#   benchmarks/start-bench-server.sh
#   WINK_RELAY_BENCH_IMAGE=my/relay:test benchmarks/start-bench-server.sh     build and run under another tag
#
# Stop with: docker compose -f benchmarks/docker/compose.yaml down -v
set -euo pipefail

here="$(cd "$(dirname "$0")" && pwd)"
root="$(cd "$here/.." && pwd)"
image="${WINK_RELAY_BENCH_IMAGE:-jchristn77/wink-relay:v0.3.0}"

echo "Building $image from $root"
docker build -f "$root/src/Wink.Relay.Server/Dockerfile" -t "$image" "$root"

echo "Starting the bench stack"
WINK_RELAY_BENCH_IMAGE="$image" docker compose -f "$here/docker/compose.yaml" up -d --build --wait --wait-timeout 300
docker compose -f "$here/docker/compose.yaml" ps

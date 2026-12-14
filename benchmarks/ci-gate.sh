#!/usr/bin/env bash
# The CI gate: runs the deterministic delivery-correctness suite against a running bench stack and compares it with the
# committed baseline. Exits with compare's code (0 no regression, 1 regression), or with the harness's code when the run
# itself could not finish (2 bad usage, 3 incomplete, 130 cancelled).
#
#   benchmarks/start-bench-server.sh && benchmarks/ci-gate.sh
#   benchmarks/ci-gate.sh --update      write a new baseline (a reviewed change: say why in the commit message)
set -euo pipefail

here="$(cd "$(dirname "$0")" && pwd)"
root="$(cd "$here/.." && pwd)"
results="$here/results"
baseline="$here/baselines/delivery-relay-synthetic.json"

update=0
for arg in ${1+"$@"}; do
  case "$arg" in
    --update) update=1 ;;
    *) echo "usage: ci-gate.sh [--update]" >&2; exit 2 ;;
  esac
done

mkdir -p "$results"
rm -f "$results"/*-delivery-relay-synthetic-gate.json "$results"/*-delivery-relay-synthetic-gate.md
rm -f "$results"/*-compare-gate.json "$results"/*-compare-gate.md

dotnet build "$root/src/Test.Relay.Benchmark/Test.Relay.Benchmark.csproj" -c Release --nologo -v quiet
harness="$root/src/Test.Relay.Benchmark/bin/Release/net10.0/Wink.Relay.Benchmark.dll"

dotnet "$harness" validate

set +e
dotnet "$harness" delivery --label gate --redact-machine
code=$?
set -e
if [ "$code" -ne 0 ] && [ "$code" -ne 1 ]; then exit "$code"; fi

candidate=""
for file in "$results"/*-delivery-relay-synthetic-gate.json; do
  candidate="$file"
done
if [ -z "$candidate" ] || [ ! -f "$candidate" ]; then
  echo "ci-gate: the delivery run wrote no report" >&2
  exit 1
fi

if [ "$update" -eq 1 ]; then
  if [ "$code" -ne 0 ]; then
    echo "ci-gate: not updating the baseline, because some probes failed" >&2
    exit 1
  fi
  mkdir -p "$(dirname "$baseline")"
  cp "$candidate" "$baseline"
  cp "${candidate%.json}.md" "${baseline%.json}.md"
  echo "ci-gate: baseline updated: $baseline"
  exit 0
fi

dotnet "$harness" compare --baseline "$baseline" --candidate "$candidate" --name gate

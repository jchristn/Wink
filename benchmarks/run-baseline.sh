#!/usr/bin/env bash
# Runs the standard suite against a running bench stack (start it with start-bench-server.sh): validate, delivery, load,
# and resilience, each with the round label given first. Any further arguments go to every command.
#
#   benchmarks/run-baseline.sh round1
#   benchmarks/run-baseline.sh round2 --relay-url http://127.0.0.1:39900
#
# Exits with the first non-zero exit code, after running every command.
set -euo pipefail

if [ $# -lt 1 ]; then
  echo "usage: run-baseline.sh <round label> [options for every command]" >&2
  exit 2
fi

here="$(cd "$(dirname "$0")" && pwd)"
root="$(cd "$here/.." && pwd)"
label="$1"
shift

dotnet build "$root/src/Test.Relay.Benchmark/Test.Relay.Benchmark.csproj" -c Release --nologo -v quiet
harness="$root/src/Test.Relay.Benchmark/bin/Release/net10.0/Wink.Relay.Benchmark.dll"

dotnet "$harness" validate

result=0
for command in delivery load resilience; do
  echo "== $command ($label)"
  set +e
  dotnet "$harness" "$command" --label "$label" ${1+"$@"}
  code=$?
  set -e
  if [ "$code" -eq 130 ]; then exit 130; fi
  if [ "$code" -ne 0 ] && [ "$result" -eq 0 ]; then result=$code; fi
done

exit "$result"

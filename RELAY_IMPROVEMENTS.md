# Relay improvements

Candidate changes to the Wink notification relay found by the benchmark suite ([BENCHMARKING.md](BENCHMARKING.md)),
ranked by value (the measured or expected effect on a named metric) and simplicity (size and risk). Each entry names
its evidence and, once built, its measured result. Change one thing per round and compare it with the previous round.

| Rank | Change | Evidence | Expected effect | Size | Status |
|---|---|---|---|---|---|
| 1 | Fail fast while Expo is unreachable or timing out: after a few consecutive timeouts or connection failures, answer `Failed` at once for a short period, as the relay already does after a 429 | Round 0 resilience, `timeout`: every request waited the full provider timeout (p50 10008 ms) for a `Failed`, and at 10 a second about 100 requests were held open at once. `down` and `error` already fail in about 5 ms | Fault-phase latency from about 10 s to a few ms; requests held open during an outage from rate times 10 s to near zero, which matters on a t4g with few connections to spare | Small: the backoff already exists for 429 | Proposed |
| 2 | Lower the default `Expo.TimeoutMs` from 10000 to about 5000 | Same run. Expo normally answers in well under a second | Halves the worst case for a Wink server waiting on the relay, without the logic of entry 1 | Trivial, but a slow Expo would fail more pushes | Proposed; measure Expo's real latency first (phase 4) |
| 3 | Let the Prometheus endpoint listen on every address | `*`, `+`, and `0.0.0.0` as `Telemetry.PrometheusHostname` all fail to start, which turns telemetry export off; scrapes must carry the configured hostname | No performance effect. Simpler monitoring setups and fewer silent telemetry failures | Small, but it is in the Radiant telemetry library rather than the relay | Proposed |

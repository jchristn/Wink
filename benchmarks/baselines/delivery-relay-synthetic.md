# Wink relay benchmark: delivery, relay-synthetic (gate)

## Provenance

| Item | Value |
|---|---|
| Started (UTC) | 2026-12-14 23:44:45 |
| Finished (UTC) | 2026-12-14 23:44:47 |
| Relay | http://127.0.0.1:39900 (version 0.1.0) |
| Expo stub | http://127.0.0.1:39901 |
| Product commit | 92b9858696aa22d8ef0964803b758cbad2218316 |
| Harness | 0.1.0+92b9858696aa22d8ef0964803b758cbad2218316, commit 92b9858696aa22d8ef0964803b758cbad2218316 |
| Machine | (redacted), macOS 26.6.0 Arm64 |
| CPU | Apple M5 Max, 18 logical processors |
| Runtime | .NET 10.0.14 |
| Container wink-relay-bench-expo-stub | wink-relay-bench-expo-stub:local, wink-relay-bench-expo-stub@sha256:dd1f1c041fe038249d53fb110e422dde614da754af3fb2be0f9686672478a16a, built 2026-12-14T23:44:30.751519754Z |
| Container wink-relay-bench-relay | jchristn77/wink-relay:v0.1.0, jchristn77/wink-relay@sha256:431e09c32623b33a29f67d1edd6f9737b480005194d9697e2216ad536850bde7, built 2026-12-14T23:06:58.234735045Z |
| External | Expo push service: replaced by the deterministic stub in this stack (http://127.0.0.1:39901); no real push is sent. |
| Dataset | relay-synthetic, sha256 9f75f8b2d6c015960ef6114f555f39dec473fb572e02f5d9b2182eb6cb9eb79c |
| Command line | `Wink.Relay.Benchmark delivery --label gate --redact-machine` |

## Delivery correctness

| Metric | Value |
|---|---|
| Probes passed | 34 of 34 |
| Pass rate (95% CI) | 100.0% (100.0% to 100.0%) |
| Positive probes passed | 15 of 15 |
| Negative probes passed (rejection rate) | 19 of 19 (100.0%) |
| Correct-route rate | 100.0% of 23 expected messages |
| Payload integrity | 100.0% |
| Misroutes | 0 |
| Duplicates | 0 |
| Payload mismatches | 0 |
| Requests with no answer | 0 |
| Latency p50 / p95 / max (ms, informational) | 2.68 / 5.078 / 30.096 |

### By probe type

| Group | Probes | Passed | Pass rate |  |
|---|---|---|---|---|
| bad-signature | 7 | 7 | 100.0% | indicative |
| cross-server | 3 | 3 | 100.0% | indicative |
| duplicate-device | 1 | 1 | 100.0% | indicative |
| gone-inactive | 1 | 1 | 100.0% | indicative |
| gone-ticket | 1 | 1 | 100.0% | indicative |
| invalid-request | 3 | 3 | 100.0% | indicative |
| max-length | 1 | 1 | 100.0% | indicative |
| mixed-batch | 1 | 1 | 100.0% | indicative |
| multi-device | 2 | 2 | 100.0% | indicative |
| partial-unknown | 1 | 1 | 100.0% | indicative |
| provider-error | 1 | 1 | 100.0% | indicative |
| provider-rate-limited | 1 | 1 | 100.0% | indicative |
| receipt-gone | 2 | 2 | 100.0% | indicative |
| replay | 1 | 1 | 100.0% | indicative |
| single-device | 3 | 3 | 100.0% | indicative |
| test-alert | 1 | 1 | 100.0% | indicative |
| ttl-bounds | 2 | 2 | 100.0% | indicative |
| unicode-payload | 1 | 1 | 100.0% | indicative |
| unknown-device | 1 | 1 | 100.0% | indicative |

### By category

| Group | Probes | Passed | Pass rate |  |
|---|---|---|---|---|
| authentication | 8 | 8 | 100.0% | indicative |
| isolation | 5 | 5 | 100.0% | indicative |
| motion | 9 | 9 | 100.0% | indicative |
| offline | 1 | 1 | 100.0% | indicative |
| provider | 7 | 7 | 100.0% | indicative |
| test | 1 | 1 | 100.0% | indicative |
| validation | 3 | 3 | 100.0% | indicative |

Groups of fewer than 20 probes are indicative.

### Failed probes

None.

## Notes

- Published baselines: none listed in benchmarks/baselines.json.
- Probes run in dataset order; some depend on earlier ones (a gone device stays gone). The bench relay asks for receipts at once and every 5 s, so the receipt probe waits up to one interval.

## Options

| Option | Value |
|---|---|
| --compose-project | wink-relay-bench |
| --connection-lifetime | 120 |
| --dataset | benchmarks/datasets/relay-synthetic.json |
| --expo-token | (set) |
| --label | gate |
| --max-connections | 512 |
| --metrics-host | wink-relay:9466 |
| --metrics-url | http://127.0.0.1:39966/metrics |
| --redact-machine | true |
| --relay-url | http://127.0.0.1:39900 |
| --resamples | 2000 |
| --results-dir | (none) |
| --seed | 20261214 |
| --stub-url | http://127.0.0.1:39901 |
| --timeout-ms | 30000 |
| --wait-timeout | 45 |

HTTP client: 512 connections per server, 30000 ms timeout, 120 s connection lifetime.

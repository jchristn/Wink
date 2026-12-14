# Relay benchmark results

Where the relay stands, round 0 (2026-12-14): every delivery probe passes, every provider fault is handled cleanly, and
on a development machine the relay takes about 1 to 3 ms of its own time per push at 10 to 200 pushes a second. **These
are local numbers from a shared development machine, not from a t4g.micro. The EC2 number is still to be measured**
(BENCHMARKING.md, phase 3).

## Hardware and environment

| Item | Value |
|---|---|
| Machine | Apple M5 Max laptop, 18 logical processors, macOS 26.6 (arm64) |
| Docker | Docker 29.9.3; containers run in Docker's Linux VM, and ports are forwarded from the VM to 127.0.0.1 |
| Relay | `jchristn77/wink-relay:v0.1.0` built from this tree at commit 92b9858 (relay sources unchanged since 47a0567), relay 0.1.0, SQLite in a named volume |
| Expo | The deterministic stub in the stack, 0 ms delay |
| Harness | Wink.Relay.Benchmark 0.1.0 on .NET 10.0.14, on the host |
| Shared with | Other Docker stacks were running on the machine (load average about 7). Latency numbers are indicative. |

## Round 0 (label `round0`)

First run of the suite against the relay as merged. Reports: `20261214-234501-delivery-relay-synthetic-round0`,
`20261214-234502-load-stub0ms-b1-round0`, `20261214-234741-resilience-provider-faults-round0` (in `results/`, not
committed; the gate baseline is in `baselines/`).

### Delivery (relay-synthetic, 34 probes)

| Metric | Value |
|---|---|
| Pass rate | 100% (34 of 34; 95% interval 100% to 100%) |
| Positive probes | 15 of 15 |
| Negative probes refused | 19 of 19 |
| Correct-route rate | 100% of 23 expected messages |
| Payload integrity | 100% |
| Misroutes, duplicates, payload mismatches | 0, 0, 0 |
| Client latency p50, p95, max (informational) | 1.6, 3.1, 3.8 ms |

Every probe type passed: single, multi, and duplicate devices, Unicode and maximum-length payloads, time-to-live bounds,
test alerts, unknown devices, another server's devices, gone at the ticket and at the receipt, provider rate limit and
error, a mixed batch, seven kinds of bad signature, a replay, and invalid requests. Each type has fewer than 20 probes,
so the per-type rates are indicative.

### Load (one device per push, stub at 0 ms)

Client latency in milliseconds over successful requests; 5 s warmup and 20 s measured per level.

| Mode | Target/s | Achieved/s | p50 | p90 | p95 | p99 | max | Errors | Relay ms (mean) | Provider ms (mean) | CPU ms per 1000 |
|---|---|---|---|---|---|---|---|---|---|---|---|
| closed, 8 workers | 10 | 10 | 5.51 | 6.98 | 7.46 | 10.0 | 13.2 | 0 | 3.06 | 0.55 | 3230 |
| closed, 8 workers | 50 | 50 | 2.69 | 3.78 | 4.18 | 6.06 | 21.0 | 0 | 1.70 | 0.32 | 1587 |
| closed, 8 workers | 200 | 200 | 1.72 | 2.71 | 3.30 | 5.27 | 19.2 | 0 | 1.16 | 0.21 | 1050 |
| open | 10 | 10 | 4.88 | 6.34 | 6.98 | 8.51 | 26.7 | 0 | 3.04 | 0.51 | 2830 |
| open | 50 | 50 | 2.63 | 3.55 | 3.92 | 6.34 | 17.6 | 0 | 1.66 | 0.30 | 1462 |
| open | 200 | 200 | 1.76 | 2.77 | 3.50 | 5.89 | 22.3 | 0 | 1.16 | 0.21 | 1046 |

Every level reconciled: the pushes the relay reported Accepted equal the messages the stub received. Latency falls as
the rate rises because connections and caches stay warm; no knee is visible up to 200 a second. CPU per push also falls
with the rate, because part of the CPU is background work during the window: the two open loop levels at 50 and 200 a
second suggest about 0.9 ms of CPU per push plus about 25 ms of CPU a second in the background (an estimate from two
points). The relay's working set stayed between 117 and 131 MiB.

**Hypothesis 1 (local):** supported on this machine. Open loop at 50 a second: 50 a second achieved, no errors, client
p95 3.9 ms against a limit of 200 ms. This does not answer the hypothesis for a t4g.micro; see phase 3.

### Resilience (open loop, 10 a second, 10 s fault)

| Scenario | Fault outcome | Fault p50 | Provider calls in the fault | 5xx | Non-JSON errors | Recovery |
|---|---|---|---|---|---|---|
| slow (2 s) | 100% Accepted | 2006 ms | 102 | 0 | 0 | 0.004 s |
| timeout (12 s, past the relay's 10 s) | 100% Failed | 10008 ms | 101 | 0 | 0 | 0.004 s |
| down (connection dropped) | 100% Failed | 5.4 ms | 102 | 0 | 0 | 0.005 s |
| error (500) | 100% Failed | 4.4 ms | 102 | 0 | 0 | 0.004 s |
| ratelimit (429, Retry-After 2 s) | 100% RateLimited | 4.2 ms | 7 | 0 | 0 | 0.41 s |

All five passed. The relay honors Retry-After: 7 provider calls in 10 s at 10 requests a second, against 100 without
backoff. With a hung provider every request waits the full 10 s provider timeout before it gets its answer; see
RELAY_IMPROVEMENTS.md.

## Defects found by the benchmarks

None in the relay. Round 0 found one defect in CI, fixed in the same change:

- `.github/workflows/tests.yml` compared `assets/grafana` with `docker/grafana/dashboards` using `diff -r`, but the relay
  added `wink-relay-*.json` to `assets/grafana` and mirrors them to `docker/relay/grafana/dashboards`, so the check
  would have failed on every commit. It now leaves the relay dashboards out of that comparison and checks them against
  the relay folder instead.

## Environment notes

- The relay's Prometheus endpoint cannot listen on a wildcard host: `*` and `+` fail with "Invalid URI" and `0.0.0.0`
  with "The request is not supported", which turns telemetry export off. The bench settings keep the production
  hostname, `wink-relay`, and the harness sends `Host: wink-relay:9466` with every scrape.
- Docker's port forwarding on macOS adds a fraction of a millisecond to every client measurement. The relay column does
  not include it.
- The machine was shared with other Docker stacks during the run (see Hardware). Run round 0 again on a quiet machine
  before treating the latency numbers as more than indicative.

## Known weaknesses of the suite

- The synthetic dataset has 34 probes and every probe type has fewer than 20, so per-type rates are indicative. Since the
  oracle is exact, the gate is strict instead of statistical.
- Relay time is a mean from histograms, not a percentile.
- The stub answers in well under a millisecond. Real Expo takes tens to hundreds of milliseconds; use `--stub-delay-ms`
  to see its effect, and phase 4 to measure it once.
- The harness and the relay share the machine, so at high rates the harness's own CPU competes with the relay. Phase 3
  puts them on separate instances.
- Receipts are checked every 5 s with no delay in the bench settings (production waits 15 minutes), so receipt checks
  run during load levels. They are part of the CPU numbers.

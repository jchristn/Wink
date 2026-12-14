# Benchmarking the Wink notification relay

This is the plan for the relay benchmark: what it measures and why, the hypotheses it tests, the metrics exactly, and
where the work stands. It follows `BENCHMARKING.md` in the requirements folder (the standard). The operator's guide is
[benchmarks/README.md](benchmarks/README.md), the numbers are in [benchmarks/RESULTS.md](benchmarks/RESULTS.md), and the
changes they suggest are in [RELAY_IMPROVEMENTS.md](RELAY_IMPROVEMENTS.md).

The relay is a networking service: a Wink server signs a request, and the relay turns it into one push per phone through
Expo. Its promises are the ones the suite checks. Every push reaches the right phone with exactly the alert it was given.
No server can reach another server's phones. A forged, replayed, or changed request delivers nothing. A phone that is
gone is reported as gone. When Expo is slow, down, failing, or rate limiting, every request still gets a clean answer.
And one small EC2 instance is enough.

Wink itself (the base station) is not covered here. It runs in a household on hardware nobody else controls, and its
costs are dominated by video, which is a different benchmark.

## Hypotheses

Written before round 0, so the results cannot be rationalized afterwards. Test them in this order.

1. **Capacity on the target instance.** One t4g.micro sustains 50 pushes a second at p95 under 200 ms of relay time with
   the provider stubbed. "Sustains" means an open loop at 50 a second for the full window with no errors and at least
   98% of the target rate achieved. "Relay time" is the time the relay itself takes; the client measurement includes it
   plus the network, so a client p95 under 200 ms supports the hypothesis.
2. **Correctness.** Every probe of the synthetic dataset passes: 100% correct routes, 100% payload integrity, and every
   negative probe refused. Anything less is a bug, not noise, because the oracle is exact.
3. **Failure handling.** With Expo slow, past the relay's timeout, dropping connections, answering 500, or answering 429,
   every request is answered 200 with the right per-device outcome, never a 5xx or a body that is not JSON. The relay
   honors Retry-After, and it works again within one second of Expo recovering (within Retry-After for a 429).

Where they stand: hypotheses 2 and 3 held in round 0. Hypothesis 1 held on a development machine (local numbers in
RESULTS.md), which says nothing about a t4g.micro: **the EC2 number is still to be measured.** The relay plan (section
9.1 of NOTIFICATION_RELAY_PLAN.md) sizes the instance as a t4g.nano; this hypothesis is stated for a t4g.micro, and the
EC2 run should measure both, because the CPU credit baseline is what decides it (see Phase 3).

## What the suite measures

| Dimension | What | Command |
|---|---|---|
| Correctness | Correct-route rate, payload integrity, per-device outcome, negative-probe rejection rate, pass rate per probe type and category | `delivery` |
| Performance | Client latency p50, p90, p95, p99, max, mean; the relay's own time from its histograms | `load` |
| Capacity | Throughput and latency at 10, 50, and 200 pushes a second, closed and open loop | `load` |
| Load path | Registration of servers and devices; every setup failure makes the run incomplete (exit 3) | every command |
| Resilience | Outcome during the fault, 5xx and non-JSON answers, provider calls during the fault (retry storms, Retry-After), recovery time, health afterwards | `resilience` |
| Cost | Relay CPU milliseconds per 1000 pushes and working set, from the relay's runtime metrics | `load` |

### Gap analysis against the reference suites

The reference suites in the standard are retrieval systems. The relay differs in ways that change the measurements:

- **No ranking.** Quality is exact, so there are no graded metrics, no judge, and no reference arm that could do
  "better". The pass rate still carries a bootstrap interval, but the gate is strict: any probe that passed in the
  baseline and fails now is a regression on its own (`compare --strict`, the default for delivery reports).
- **The expensive dependency is Expo.** The stub replaces it completely, speaks its protocol, and is deterministic, so
  the gate needs no network and no secrets.
- **The floor is the stub itself.** A push relay adds a hop. The floor is the provider's own time, which the relay's
  histograms report next to the relay's time on every load level. There is no reference arm.
- **No public dataset fits.** The catalog's networking datasets (MAWI, CAIDA, WikiBench, CIC-IDS2017) are packet and
  HTTP traces with no notion of a signed push to a device, and no published push relay benchmark exists. The live tier
  does not apply either: real traffic would mean real push tokens and alert text, which the relay promises not to keep.
  The suite therefore uses only the synthetic tier.
- **No ingestion of unstructured content**, so the local corpora do not apply.

## Datasets

| Tier | Dataset | Size | Purpose |
|---|---|---|---|
| Synthetic | `benchmarks/datasets/relay-synthetic.json`, built by `build-relay-synthetic.py` | 2 households, 8 devices, 34 probes (19 negative) | Every routing, payload, provider outcome, and authentication case, in the CI gate |
| Generated | Load workloads: one server, 50 devices, one device per push | Set by flags | Capacity and latency |
| Generated | Fault scenarios: one server, 10 devices | Set by flags | Resilience |

The format is in [benchmarks/datasets/SCHEMA.md](benchmarks/datasets/SCHEMA.md). Probe types: single, multi, and
duplicate devices, Unicode and maximum-length payloads, time-to-live bounds, test alerts, unknown devices, another
server's devices, gone at the ticket and at the receipt, provider rate limit and provider error, mixed batches, seven
kinds of bad signature, a replayed request, and invalid requests. Every type has fewer than 20 probes, so per-type pass
rates are indicative; the overall rate is the gated number.

## Metric definitions

- **Pass rate**: probes that passed every check divided by all probes. A probe with no answer scores 0 and stays in the
  mean. 95% interval from a percentile bootstrap, 2000 resamples, seed 20261214.
- **Correct-route rate**: expected messages that reached the right token, divided by expected messages.
- **Payload integrity**: of the messages that reached the right token, those whose bearer token, title, body, data
  (exactly `EventId`, `CameraId`, `EventType`), sound, priority, channel, and time to live were exact.
- **Misroute**: any message to a token the probe should not reach. **Duplicate**: a second copy of an expected message.
- **Negative rejection rate**: negative probes passed, divided by negative probes.
- **Latency**: client-side, in milliseconds, successful requests only, nearest-rank percentiles (the value at rank
  ceil(p times n)). Open loop measures from the scheduled send time, closed loop from the actual send time.
- **Throughput**: successful requests divided by the measured time, from the first scheduled send to the last answer.
  Failed requests never count.
- **Error rate**: failed requests (including open loop sends skipped at the in-flight cap) divided by requests sent.
- **Relay time**: the relay's server-side request time minus its provider wait, from the difference of
  `http_server_request_duration_seconds` (route `/v1.0/notifications/`) and `wink_relay_provider_duration_seconds`
  (operation `send`) between scrapes before and after the measured window. A mean, because histograms give no exact
  percentile.
- **Reconciliation**: pushes the relay reported Accepted during a level equal the messages the stub received.
- **CPU per 1000 pushes**: the difference of `dotnet_process_cpu_time_seconds_total` over the measured window, per
  notification request. It includes the relay's background work during the window (receipt checks, timers).
- **Recovery time**: from the moment the stub is healthy again to the answer of the first request sent after it that
  succeeded.

## Product hooks (phase 0)

None were needed. The relay already exposes what the suite reads: the public routes, per-device outcomes in every
answer, device state through `GET /v1.0/devices`, a configurable Expo base URL (`Expo.BaseUrl`), and Prometheus
histograms for the request and the provider call. The harness never reads the relay's database.

## Phases

1. **Phase 1, done.** Harness, stub, isolated stack, synthetic dataset, delivery gate in CI, round 0 on a development
   machine.
2. **Phase 2.** Run round 0 again on a quiet machine (the first one was shared; RESULTS.md says so) and record the
   capacity knee with `load --rates 200,500,1000,2000`.
3. **Phase 3, the EC2 number.** Run the same stack on a t4g.micro and a t4g.nano (arm64, Ubuntu 24.04, gp3), with the
   harness on a second instance in the same subnet, `--relay-url` and `--stub-url` pointed at it. Record CPU credit
   balance before and after a 30 minute open loop at 50 a second: the relay used about 1.5 CPU seconds per 1000 pushes
   on the development machine, and a t4g's baseline (10% of each vCPU on a micro, 5% on a nano) may be what limits a
   sustained rate rather than latency.
4. **Phase 4.** Real Expo, once, by hand, with a test device and a spend of zero: the stub's latency is a floor, and
   one run against Expo shows the real provider share.

## Status

- [x] `src/Test.Relay.Benchmark` in the solution, process `Wink.Relay.Benchmark`, no product references
- [x] `benchmarks/` layout, `.gitignore`, isolated stack on 127.0.0.1:399xx with the shipping relay image
- [x] `validate`, `delivery`, `load`, `resilience`, `compare`, `history`, `stub`, with exit codes 0, 1, 2, 3, and 130
- [x] Synthetic dataset with negative probes, validated, built by a committed script
- [x] Reports as JSON and Markdown with provenance (dirty trees including untracked files, harness commit, image
      digests, dataset hash)
- [x] Warmup, drain at the deadline, open loop mode
- [x] Deterministic Expo stub; the provider time is reported as the floor
- [x] Paired, significance-gated, strict `compare` for delivery, load, and resilience reports, saved to disk
- [x] `ci-gate` with a committed baseline, run by `.github/workflows/relay-benchmark.yml` on every push and pull request
- [x] Matching `.sh` and `.bat` scripts
- [x] Round 0 on a development machine, recorded as local numbers
- [ ] Round 0 on a quiet machine (phase 2)
- [ ] The t4g.micro and t4g.nano numbers (phase 3)

## Where the implementation departs from this plan and the standard

- **The relay runs from an image, not from the working tree.** The standard's `start-bench-server` runs the product
  from the working tree. The relay ships only as a Docker image, so `start-bench-server` builds that image from the
  working tree under the shipped tag and runs it. The image digest in each report identifies the build.
- **The stub runs in a container, not in the harness process.** The relay runs in Docker and must reach the stub by
  name on the compose network, so the stub is the harness's own `stub` command in a second container. It is still the
  harness's code.
- **Bench settings are mounted read-only** rather than copied into a run folder, which gives the same guarantee: every
  start uses the committed file, and nothing the relay writes persists. The relay database lives in a named volume that
  `down -v` deletes.
- **No collector.** The standard asks for the collector the product exports to. The harness scrapes the relay's own
  Prometheus endpoint directly, so traces (OTLP) are off in the bench settings and no collector runs.
- **Strict delivery comparison.** The standard's tolerance and significance rule would let a single broken probe out of
  34 through. The delivery suite is deterministic, so `compare` also fails on any probe that went from pass to fail.
  This is the stricter requirement, as the standard asks when two rules conflict.
- **Bench limits are raised.** The bench settings raise the per-server and per-device push limits and the registration
  limit, so load runs measure delivery rather than the limiter. The signature lockout keeps its production values.
- **Nonces are random.** Request nonces come from a secure random generator, as the relay requires. They do not affect
  any result, so they are not seeded.

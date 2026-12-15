# Relay benchmark

The benchmark suite of the Wink notification relay. The plan and the hypotheses are in
[../BENCHMARKING.md](../BENCHMARKING.md); the numbers are in [RESULTS.md](RESULTS.md).

The harness is `src/Test.Relay.Benchmark` (process `Wink.Relay.Benchmark`). It talks to the relay only over HTTP, the way
a Wink server does, and signs requests itself from the documented scheme. Everything runs against an isolated stack: the
shipping relay image and a deterministic Expo push stub. No push ever reaches Expo, Apple, or Google.

## Quick start

macOS and Linux:

```sh
benchmarks/start-bench-server.sh      # build the relay image from this tree and start the stack
benchmarks/ci-gate.sh                 # the CI gate: delivery correctness against the committed baseline
benchmarks/run-baseline.sh round1     # the standard suite, labeled round1
docker compose -f benchmarks/docker/compose.yaml down -v    # stop and reset everything
```

Windows: the same with `.bat`.

Needs Docker with Compose and the .NET 10 SDK.

## The stack

`docker/compose.yaml`, compose project `wink-relay-bench`, every port on 127.0.0.1:

| Port | Service |
|---|---|
| 39900 | Relay API (`jchristn77/wink-relay:v0.2.0`, the tag `docker/relay/compose.yaml` ships, built from this tree by `start-bench-server`) |
| 39901 | Expo stub: `/--/api/v2/push/send`, `/--/api/v2/push/getReceipts`, and the control routes under `/stub` |
| 39966 | Relay Prometheus endpoint; it answers only with `Host: wink-relay:9466`, which the harness sends |

This suite uses the 399xx block. Pick another block for another benchmark on the same machine.

The relay reads `docker/config/relay.json`, mounted read-only, so every start uses the committed bench settings. They
differ from production in these ways: the Expo base URL points at the stub, receipts are checked at once and every 5
seconds, the push and registration limits are raised so load runs measure delivery and not the limiter, forwarded
headers are not trusted, and traces are off. The keys in `compose.yaml` say they are for the benchmark, and nothing else
uses them. `WINK_RELAY_BENCH_IMAGE` runs another relay image.

The stub is the harness's own `stub` command in a container (`docker/expo-stub.Dockerfile`). It answers by a marker in
each push token, the same convention as `src/Test.Shared/FakeExpoPush.cs`: `Gone` gets the ticket error
`DeviceNotRegistered`, `Rate` gets `MessageRateExceeded`, `Creds` gets `InvalidCredentials`, `Late` gets an ok ticket
whose receipt says `DeviceNotRegistered`, and anything else is accepted. Ticket IDs count up, so nothing is random.
`POST /stub/mode` switches it to `Slow`, `Error` (500), `Down` (drops the connection), or `RateLimit` (429 with
Retry-After); `GET /stub/messages?eventId=` returns what arrived; `GET /stub/stats` counts everything.

Each run registers new servers at the relay, so runs never share state. `down -v` deletes the relay's database.

## Commands

Run with `dotnet run --project src/Test.Relay.Benchmark -c Release -- <command> [options]`, or the built
`Wink.Relay.Benchmark.dll`.

| Command | What it does |
|---|---|
| `validate` | Checks a dataset against [datasets/SCHEMA.md](datasets/SCHEMA.md) |
| `delivery` | Sends every probe and checks the relay's answer and what reached the stub. Deterministic: the CI gate |
| `load` | Closed and open loop at fixed rates, with warmup, drain, server-side breakdown, and a count reconciliation |
| `resilience` | Expo slow, past the relay's timeout, down, failing, and rate limiting |
| `compare` | Paired comparison of two reports of the same kind; exit 1 on regression |
| `history` | Every round side by side, per probe type or level, with the net change |
| `stub` | Runs the Expo stub on its own |

Exit codes: 0 success, 1 failure or regression, 2 bad usage, 3 incomplete run (setup failed, results not comparable),
130 cancelled.

### Examples

```sh
H="dotnet run --project src/Test.Relay.Benchmark -c Release --"
$H validate
$H delivery --label round1
$H load --label round1                                   # 10, 50, 200 a second, closed and open loop
$H load --rates 200,500,1000,2000 --modes open --label knee
$H load --batch 4 --label batch4                         # four phones per alert
$H load --stub-delay-ms 150 --label expo-like            # a provider that takes 150 ms
$H resilience --label round1
$H resilience --scenarios ratelimit --retry-after 5
$H compare --baseline benchmarks/results/A.json --candidate benchmarks/results/B.json
$H history --rounds R0=round0,R1=round1
```

### Options

| Option | Default | Commands | Meaning |
|---|---|---|---|
| `--relay-url` | `http://127.0.0.1:39900` | delivery, load, resilience | Relay under test |
| `--stub-url` | `http://127.0.0.1:39901` | delivery, load, resilience | Expo stub |
| `--metrics-url` | `http://127.0.0.1:39966/metrics` | load | Relay Prometheus endpoint; empty to skip the breakdown |
| `--metrics-host` | `wink-relay:9466` | load | Host header of the scrape |
| `--expo-token` | the bench token | delivery, stub | Bearer token the relay sends; also `WINK_RELAY_BENCH_EXPO_TOKEN`. Never written to a report |
| `--label` | none | all that write reports | Round or variant name, in the file name |
| `--results-dir` | `benchmarks/results` | all | Where reports go (resolved from the repository root, never the working directory) |
| `--redact-machine` | false | delivery, load, resilience | Write "(redacted)" for the machine name; the gate uses it for committed baselines |
| `--max-connections` | 512 | delivery, load, resilience | Connection limit of the pooled client |
| `--timeout-ms` | 30000 | delivery, load, resilience | Client timeout per request |
| `--connection-lifetime` | 120 | delivery, load, resilience | Seconds a pooled connection lives |
| `--compose-project` | `wink-relay-bench` | delivery, load, resilience | Whose containers' image digests go into the report |
| `--dataset` | `benchmarks/datasets/relay-synthetic.json` | validate, delivery | Dataset file |
| `--wait-timeout` | 45 | delivery | Seconds to wait for a receipt to mark a device gone |
| `--seed`, `--resamples` | 20261214, 2000 | delivery, compare | Bootstrap |
| `--rates` | `10,50,200` | load | Target requests a second |
| `--modes` | `closed,open` | load | Loop modes |
| `--duration`, `--warmup` | 20, 5 | load | Seconds measured and seconds of unmeasured warmup per level |
| `--devices`, `--batch` | 50, 1 | load | Devices registered, devices per request |
| `--workers` | 8 | load | Closed loop workers |
| `--max-in-flight` | 2000 | load | Open loop cap; sends past it are skipped and counted as failures |
| `--stub-delay-ms` | 0 | load | Stub delay on every send |
| `--settle-ms` | 1500 | load | Wait before the closing scrape |
| `--hypothesis-rate`, `--hypothesis-p95-ms` | 50, 200 | load | The level and limit of hypothesis 1 |
| `--scenarios` | `slow,timeout,down,error,ratelimit` | resilience | Faults to inject |
| `--rate`, `--devices` | 10, 10 | resilience | Open loop rate and devices |
| `--before-seconds`, `--fault-seconds`, `--recovery-timeout` | 3, 10, 30 | resilience | Phase lengths |
| `--slow-ms`, `--hang-ms`, `--retry-after` | 2000, 12000, 2 | resilience | Stub delay for slow and timeout (past the relay's 10 s), Retry-After for rate limiting |
| `--baseline`, `--candidate` | required | compare | Reports to compare |
| `--tolerance`, `--alpha`, `--latency-tolerance` | 0.01, 0.05, 0.2 | compare | Quality drop, significance level, relative latency growth |
| `--strict` | true | compare | Any delivery probe that went from pass to fail is a regression |
| `--allow-partial` | false | compare | Compare the common items when the sets differ |
| `--name`, `--output-dir` | report name, candidate's folder | compare | Output file name and folder |
| `--rounds` | every label | history | `R1=<label or UTC timestamp prefix>,R2=...` |
| `--listen` | `http://127.0.0.1:39901/` | stub | Listener prefix |

## Reports

Every run writes `results/<yyyyMMdd-HHmmss UTC>-<kind>-<dataset>[-<label>].json` and `.md`. The JSON has every option,
the provenance (commits, dirty state including untracked files, machine, image digests, dataset hash, command line), and
every per-probe outcome or latency sample. The Markdown opens with the provenance and then the summary tables. `results/`
is ignored by git; `baselines/` holds the reports the gate compares against.

A run that could not register every server and device starts with a bold "Incomplete run" banner and exits 3. Its
numbers are not comparable. If a run is thrown out, rename both files with a suffix such as `-void` and add a line at the
top of the Markdown saying why.

## Reading results

- **Delivery** is exact. Anything below 100% is a bug: read the failed probes table. A misroute (a message to a token
  that should get nothing) or a payload mismatch is the worst kind.
- **Load**: trust the open loop for latency; the closed loop hides stalls. "Relay ms" is the relay's own time without
  the provider; "Reconciled: NO" means accepted pushes and stub messages differ, which is a delivery bug under load.
  Look for the knee: the rate where p95 starts climbing faster than throughput.
- **Resilience**: every scenario should answer 200 with the expected outcome, no 5xx, no non-JSON errors, few provider
  calls during the fault (a retry storm shows up here), and recover quickly.
- **Indicative** means fewer than 20 probes in a group: treat the rate as a hint.
- Latency belongs to the machine. Compare rounds only on the same machine, and say in RESULTS.md when the machine was
  shared with anything else.

## The CI gate

`ci-gate.sh` and `.bat` run `delivery` (with `--label gate --redact-machine`), then `compare` against
`baselines/delivery-relay-synthetic.json`, and exit with compare's code. They delete the previous gate's reports first.
`.github/workflows/relay-benchmark.yml` runs it on every push to every branch and every pull request, on
`ubuntu-latest` only, because the stack needs Docker and GitHub Actions runs Docker on Linux runners. It uploads
`results/` with `if: always()`.

Load and resilience are not in the gate: their results depend on wall-clock time and the machine. They run by hand with
`run-baseline`, on the maintainer's machine, before a release and after any change to the relay's delivery path.

`ci-gate --update` writes a new baseline. It refuses when a probe fails. A baseline update is a reviewed change: say why
in the commit message.

## Datasets

`datasets/relay-synthetic.json` is built by `datasets/build-relay-synthetic.py` (standard library only):

```sh
python3 benchmarks/datasets/build-relay-synthetic.py
dotnet run --project src/Test.Relay.Benchmark -c Release -- validate
benchmarks/ci-gate.sh --update     # the probe set changed, so the baseline must too
```

There is no live tier (real traffic would carry push tokens and alert text) and no public dataset fits (see
BENCHMARKING.md), so nothing is downloaded and `data/` stays empty.

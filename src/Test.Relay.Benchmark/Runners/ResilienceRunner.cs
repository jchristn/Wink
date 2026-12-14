namespace Test.Relay.Benchmark.Runners
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Globalization;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Relay.Benchmark.Client;
    using Test.Relay.Benchmark.Metrics;
    using Test.Relay.Benchmark.Reporting;

    /// <summary>
    /// The resilience command: for each injected provider failure (slow, slower than the relay's timeout, down, failing,
    /// rate limiting), sends a steady open loop before, during, and after the fault, and checks that the relay answers every
    /// request cleanly with the right per-device outcome, never with a 5xx or a body that is not JSON, recovers once the
    /// provider does, and stays healthy.
    /// </summary>
    public static class ResilienceRunner
    {
        #region Public-Methods

        /// <summary>
        /// Run the command.
        /// </summary>
        /// <param name="arguments">Command line.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Exit code.</returns>
        public static async Task<int> RunAsync(BenchmarkArguments arguments, CancellationToken token)
        {
            List<string> names = arguments.GetList("scenarios", "slow,timeout,down,error,ratelimit");
            int rate = arguments.GetInt("rate", 10, 1, 10000);
            double before = arguments.GetDouble("before-seconds", 3, 1, 600);
            double fault = arguments.GetDouble("fault-seconds", 10, 1, 3600);
            double recoveryTimeout = arguments.GetDouble("recovery-timeout", 30, 1, 600);
            int slowMs = arguments.GetInt("slow-ms", 2000, 1, 60000);
            int hangMs = arguments.GetInt("hang-ms", 12000, 1, 120000);
            int retryAfter = arguments.GetInt("retry-after", 2, 1, 60);
            int deviceCount = arguments.GetInt("devices", 10, 1, 1000);

            Dictionary<string, ResilienceScenario> known = new Dictionary<string, ResilienceScenario>(StringComparer.Ordinal)
            {
                { "slow", new ResilienceScenario { Name = "slow", Mode = "Slow", DelayMs = slowMs, Outcome = "Accepted", MinimumMedianMs = slowMs, Expected = "Accepted, about " + slowMs + " ms slower" } },
                { "timeout", new ResilienceScenario { Name = "timeout", Mode = "Slow", DelayMs = hangMs, Outcome = "Failed", Expected = "Failed after the relay's provider timeout (Expo.TimeoutMs)" } },
                { "down", new ResilienceScenario { Name = "down", Mode = "Down", Outcome = "Failed", Expected = "Failed at once (connection dropped)" } },
                { "error", new ResilienceScenario { Name = "error", Mode = "Error", Outcome = "Failed", Expected = "Failed (provider 500)" } },
                { "ratelimit", new ResilienceScenario { Name = "ratelimit", Mode = "RateLimit", Outcome = "RateLimited", Expected = "RateLimited, then back off for Retry-After " + retryAfter + " s" } }
            };

            List<ResilienceScenario> scenarios = new List<ResilienceScenario>();
            foreach (string name in names)
            {
                ResilienceScenario? scenario;
                if (!known.TryGetValue(name, out scenario)) throw new UsageException("--scenarios entries must be " + String.Join(", ", known.Keys) + ".");
                scenarios.Add(scenario);
            }

            using (BenchmarkContext context = new BenchmarkContext(arguments, token))
            {
                arguments.EnsureNoUnknown();
                string? stack = await Provisioner.CheckStackAsync(context).ConfigureAwait(false);
                if (stack != null)
                {
                    Console.Error.WriteLine(stack);
                    return ExitCodes.Failure;
                }

                BenchmarkReport report = new BenchmarkReport { Kind = "resilience", Dataset = "provider-faults", Label = context.Label, StartedUtc = DateTime.UtcNow };
                report.Http = new HttpClientSettings { MaxConnectionsPerServer = context.MaxConnections, TimeoutMs = context.TimeoutMs, ConnectionLifetimeSeconds = context.ConnectionLifetimeSeconds };
                report.Provenance = await ProvenanceCollector.CollectAsync(context, "provider-faults", null).ConfigureAwait(false);
                string runTag = report.StartedUtc.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);

                List<string[]> devices = new List<string[]>();
                for (int i = 0; i < deviceCount; i++) devices.Add(new string[] { "faults-" + i, "Ios", "ExponentPushToken[benchFaults-" + runTag + "-" + i.ToString("D4", CultureInfo.InvariantCulture) + "]" });
                ProvisionedServer server = await Provisioner.ProvisionAsync(context, "bench resilience " + runTag, devices, report.IncompleteReasons, token).ConfigureAwait(false);
                if (server.Credentials == null || server.DeviceIds.Count < 1)
                {
                    foreach (string reason in report.IncompleteReasons) Console.Error.WriteLine(reason);
                    Console.Error.WriteLine("Incomplete run: no server or devices could be registered.");
                    return ExitCodes.Incomplete;
                }

                LoadOperation operation = new LoadOperation(context.Relay, server.Credentials, server.DeviceIds.Values.ToList(), 1, token);
                ResilienceResult result = new ResilienceResult();
                try
                {
                    foreach (ResilienceScenario scenario in scenarios)
                    {
                        ResilienceScenarioResult outcome = await RunScenarioAsync(context, operation, scenario, rate, before, fault, recoveryTimeout, retryAfter, token).ConfigureAwait(false);
                        result.Scenarios.Add(outcome);
                        Console.WriteLine("  " + (outcome.Passed ? "pass" : "FAIL") + " " + scenario.Name + ": " + Markdown.Percent(outcome.FaultOutcomeRate) + " " + scenario.Outcome
                            + ", recovery " + (outcome.RecoverySeconds.HasValue ? Markdown.Number(outcome.RecoverySeconds.Value) + " s" : "none")
                            + (outcome.Passed ? String.Empty : ": " + String.Join("; ", outcome.Failures)));
                    }
                }
                finally
                {
                    await context.Stub.SetModeAsync(new StubModeBody { Mode = "Ok", DelayMs = 0 }, CancellationToken.None).ConfigureAwait(false);
                }

                report.Resilience = result;
                report.Incomplete = report.IncompleteReasons.Count > 0;
                report.Options = arguments.Used;
                report.Notes.Add(BaselinesFile.Load(context.RepositoryRoot).Describe("provider-faults"));
                report.Notes.Add("Each scenario sends an open loop at " + rate + "/s: " + Markdown.Number(before) + " s healthy, " + Markdown.Number(fault) + " s with the fault, then until the first success after the provider recovers (at most " + Markdown.Number(recoveryTimeout) + " s) plus 2 s.");
                report.Notes.Add("Recovery time runs from the moment the stub is healthy again to the answer of the first request sent after it that succeeded.");
                report.FinishedUtc = DateTime.UtcNow;
                string written = await ReportWriter.WriteAsync(report, context.ResultsDirectory, token).ConfigureAwait(false);
                Console.WriteLine("report: " + written);
                if (report.Incomplete) return ExitCodes.Incomplete;
                return result.Scenarios.All(s => s.Passed) ? ExitCodes.Success : ExitCodes.Failure;
            }
        }

        #endregion

        #region Private-Methods

        private static async Task<ResilienceScenarioResult> RunScenarioAsync(BenchmarkContext context, LoadOperation operation, ResilienceScenario scenario, int rate, double before, double fault, double recoveryTimeout, int retryAfter, CancellationToken token)
        {
            ResilienceScenarioResult outcome = new ResilienceScenarioResult { Name = scenario.Name, StubMode = scenario.Mode, DelayMs = scenario.DelayMs, Expected = scenario.Expected, FaultOutcome = scenario.Outcome };
            await context.Stub.SetModeAsync(new StubModeBody { Mode = "Ok", DelayMs = 0 }, token).ConfigureAwait(false);
            List<OperationResult> healthy = await RateLoop.OpenAsync(rate, before, 10000, "before", operation.SendAsync, null, token).ConfigureAwait(false);

            StubStats statsBefore = await context.Stub.GetStatsAsync(token).ConfigureAwait(false);
            await context.Stub.SetModeAsync(new StubModeBody { Mode = scenario.Mode, DelayMs = scenario.DelayMs, RetryAfterSeconds = retryAfter }, token).ConfigureAwait(false);
            Stopwatch faultWatch = Stopwatch.StartNew();

            // The fault phase's requests may outlast it (a hung provider), so they finish in the background while the
            // recovery phase starts on time.
            Task<List<OperationResult>> faultTask = RateLoop.OpenAsync(rate, fault, 10000, "fault", operation.SendAsync, () => faultWatch.Elapsed.TotalSeconds >= fault, token);
            while (faultWatch.Elapsed.TotalSeconds < fault && !faultTask.IsCompleted) await Task.Delay(50, token).ConfigureAwait(false);

            await context.Stub.SetModeAsync(new StubModeBody { Mode = "Ok", DelayMs = 0 }, token).ConfigureAwait(false);
            StubStats statsAfter = await context.Stub.GetStatsAsync(token).ConfigureAwait(false);
            outcome.ProviderCalls = statsAfter.FaultAnswers - statsBefore.FaultAnswers;
            long recoveredAt = Stopwatch.GetTimestamp();
            long firstSuccessEnd = 0;
            List<OperationResult> recoveryResults = new List<OperationResult>();
            Func<bool> stop = () =>
            {
                long now = Stopwatch.GetTimestamp();
                long found = Interlocked.Read(ref firstSuccessEnd);
                if (found == 0)
                {
                    OperationResult[] snapshot;
                    lock (recoveryResults)
                    {
                        snapshot = recoveryResults.ToArray();
                    }

                    foreach (OperationResult r in snapshot)
                    {
                        if (r.Success && r.EndTicks > 0 && (found == 0 || r.EndTicks < found)) found = r.EndTicks;
                    }

                    if (found != 0) Interlocked.Exchange(ref firstSuccessEnd, found);
                }

                if (found != 0) return (now - found) / (double)Stopwatch.Frequency >= 2;
                return (now - recoveredAt) / (double)Stopwatch.Frequency >= recoveryTimeout;
            };

            Task<List<OperationResult>> recoveryTask = RateLoop.OpenAsync(rate, recoveryTimeout + 3, 10000, "recovery", async (i, r) =>
            {
                lock (recoveryResults)
                {
                    recoveryResults.Add(r);
                }

                await operation.SendAsync(i, r).ConfigureAwait(false);
            }, stop, token);

            List<OperationResult> faulted = await faultTask.ConfigureAwait(false);
            List<OperationResult> recovery = await recoveryTask.ConfigureAwait(false);

            outcome.Phases.Add(Phase("before", before, healthy));
            outcome.Phases.Add(Phase("fault", fault, faulted));
            double recoverySeconds = recovery.Count > 0 ? (recovery.Max(r => r.EndTicks) - recoveredAt) / (double)Stopwatch.Frequency : 0;
            outcome.Phases.Add(Phase("recovery", recoverySeconds, recovery));

            OperationResult? firstSuccess = recovery.Where(r => r.Success).OrderBy(r => r.EndTicks).FirstOrDefault();
            if (firstSuccess != null) outcome.RecoverySeconds = LatencyStats.Round((firstSuccess.EndTicks - recoveredAt) / (double)Stopwatch.Frequency);

            List<OperationResult> all = healthy.Concat(faulted).Concat(recovery).Where(r => !r.Skipped).ToList();
            outcome.ServerErrors = all.Count(r => r.StatusCode >= 500);
            outcome.UncleanErrors = all.Count(r => r.StatusCode >= 300 && !r.BodyIsJson);
            List<OperationResult> faultAnswered = faulted.Where(r => !r.Skipped).ToList();
            outcome.FaultOutcomeRate = faultAnswered.Count > 0 ? LatencyStats.Round((double)faultAnswered.Count(r => r.StatusCode == 200 && r.Outcomes.Count > 0 && r.Outcomes.All(o => o == scenario.Outcome)) / faultAnswered.Count) : 0;

            RelayCall<HealthBody> health = await context.Relay.HealthAsync(token).ConfigureAwait(false);
            outcome.HealthyAfter = health.Ok;

            if (healthy.Any(r => !r.Success)) outcome.Failures.Add(healthy.Count(r => !r.Success) + " requests failed before the fault");
            if (outcome.FaultOutcomeRate < 0.9) outcome.Failures.Add("only " + Markdown.Percent(outcome.FaultOutcomeRate) + " of fault-phase requests were " + scenario.Outcome);
            if (outcome.ServerErrors > 0) outcome.Failures.Add(outcome.ServerErrors + " answers were 5xx");
            if (outcome.UncleanErrors > 0) outcome.Failures.Add(outcome.UncleanErrors + " error answers were not JSON");
            if (!outcome.RecoverySeconds.HasValue) outcome.Failures.Add("no success within " + Markdown.Number(recoveryTimeout) + " s after the provider recovered");
            if (!outcome.HealthyAfter) outcome.Failures.Add("the health route did not answer afterwards");
            int faultSent = outcome.Phases[1].Sent;
            if (outcome.ProviderCalls > faultSent + 2) outcome.Failures.Add("the relay called the provider " + outcome.ProviderCalls + " times for " + faultSent + " requests (a retry storm)");
            if (scenario.Mode == "RateLimit")
            {
                long allowed = (long)Math.Ceiling(fault / retryAfter) + 2;
                if (outcome.ProviderCalls > allowed) outcome.Failures.Add("the relay called the provider " + outcome.ProviderCalls + " times in " + Markdown.Number(fault) + " s despite Retry-After " + retryAfter + " s (at most " + allowed + " expected)");
            }

            double faultMedian = outcome.Phases[1].Latency.P50;
            if (scenario.MinimumMedianMs > 0 && faultMedian < scenario.MinimumMedianMs) outcome.Failures.Add("fault-phase median " + Markdown.Number(faultMedian) + " ms is below the injected " + scenario.MinimumMedianMs + " ms, so the fault was not in effect");
            outcome.Passed = outcome.Failures.Count == 0;
            return outcome;
        }

        private static ResiliencePhaseResult Phase(string name, double seconds, List<OperationResult> results)
        {
            ResiliencePhaseResult phase = new ResiliencePhaseResult { Phase = name, Seconds = LatencyStats.Round(seconds), Sent = results.Count(r => !r.Skipped) };
            foreach (OperationResult r in results.Where(r => !r.Skipped))
            {
                string status = r.StatusCode.ToString(CultureInfo.InvariantCulture);
                phase.Statuses[status] = phase.Statuses.GetValueOrDefault(status) + 1;
                foreach (string o in r.Outcomes) phase.Outcomes[o] = phase.Outcomes.GetValueOrDefault(o) + 1;
            }

            phase.Latency = LatencyStats.From(results.Where(r => !r.Skipped && r.StatusCode != 0).Select(r => r.FromScheduledMs));
            return phase;
        }

        #endregion
    }
}

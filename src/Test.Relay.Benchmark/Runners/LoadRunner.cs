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
    /// The load command: pushes at fixed rates in closed and open loop, with a warmup before each level, a drain at its end,
    /// the relay's own histograms for a server-side breakdown, and a count reconciliation against the stub.
    /// </summary>
    public static class LoadRunner
    {
        #region Public-Members

        /// <summary>
        /// The first hypothesis of BENCHMARKING.md.
        /// </summary>
        public const string Hypothesis = "One t4g.micro sustains 50 pushes a second at p95 under 200 ms of relay time with the provider stubbed.";

        #endregion

        #region Public-Methods

        /// <summary>
        /// Run the command.
        /// </summary>
        /// <param name="arguments">Command line.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Exit code.</returns>
        public static async Task<int> RunAsync(BenchmarkArguments arguments, CancellationToken token)
        {
            List<int> rates = arguments.GetIntList("rates", "10,50,200", 1, 100000);
            List<string> modes = arguments.GetList("modes", "closed,open");
            double duration = arguments.GetDouble("duration", 20, 1, 3600);
            double warmup = arguments.GetDouble("warmup", 5, 0, 600);
            int deviceCount = arguments.GetInt("devices", 50, 1, 1000);
            int batch = arguments.GetInt("batch", 1, 1, 50);
            int workers = arguments.GetInt("workers", 8, 1, 4096);
            int maxInFlight = arguments.GetInt("max-in-flight", 2000, 1, 100000);
            int stubDelay = arguments.GetInt("stub-delay-ms", 0, 0, 60000);
            int settleMs = arguments.GetInt("settle-ms", 1500, 0, 60000);
            int hypothesisRate = arguments.GetInt("hypothesis-rate", 50, 1, 100000);
            double hypothesisP95 = arguments.GetDouble("hypothesis-p95-ms", 200, 1, 600000);
            foreach (string mode in modes)
            {
                if (mode != "closed" && mode != "open") throw new UsageException("--modes entries must be closed or open.");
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

                string workload = "stub" + stubDelay + "ms-b" + batch.ToString(CultureInfo.InvariantCulture);
                BenchmarkReport report = new BenchmarkReport { Kind = "load", Dataset = workload, Label = context.Label, StartedUtc = DateTime.UtcNow };
                report.Http = new HttpClientSettings { MaxConnectionsPerServer = context.MaxConnections, TimeoutMs = context.TimeoutMs, ConnectionLifetimeSeconds = context.ConnectionLifetimeSeconds };
                report.Provenance = await ProvenanceCollector.CollectAsync(context, workload, null).ConfigureAwait(false);
                string runTag = report.StartedUtc.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);

                await context.Stub.SetModeAsync(new StubModeBody { Mode = "Ok", DelayMs = stubDelay }, token).ConfigureAwait(false);
                List<string[]> devices = new List<string[]>();
                for (int i = 0; i < deviceCount; i++)
                {
                    devices.Add(new string[] { "load-" + i, i % 2 == 0 ? "Ios" : "Android", "ExponentPushToken[benchLoad-" + runTag + "-" + i.ToString("D4", CultureInfo.InvariantCulture) + "]" });
                }

                Console.WriteLine("load: registering " + deviceCount + " devices");
                ProvisionedServer server = await Provisioner.ProvisionAsync(context, "bench load " + runTag, devices, report.IncompleteReasons, token).ConfigureAwait(false);
                if (server.Credentials == null || server.DeviceIds.Count < 1)
                {
                    foreach (string reason in report.IncompleteReasons) Console.Error.WriteLine(reason);
                    Console.Error.WriteLine("Incomplete run: no server or devices could be registered.");
                    return ExitCodes.Incomplete;
                }

                LoadOperation operation = new LoadOperation(context.Relay, server.Credentials, devices.Where(d => server.DeviceIds.ContainsKey(d[0])).Select(d => server.DeviceIds[d[0]]).ToList(), batch, token);
                LoadResult result = new LoadResult();
                try
                {
                    foreach (string mode in modes)
                    {
                        foreach (int rate in rates)
                        {
                            LoadLevelResult level = await RunLevelAsync(context, operation, mode, rate, duration, warmup, workers, maxInFlight, batch, settleMs, token).ConfigureAwait(false);
                            result.Levels.Add(level);
                            Console.WriteLine("  " + mode + " " + rate + "/s: " + Markdown.Number(level.Throughput) + "/s achieved, p50 " + Markdown.Number(level.Latency.P50) + " ms, p95 " + Markdown.Number(level.Latency.P95) + " ms, p99 " + Markdown.Number(level.Latency.P99) + " ms, " + level.Failed + " failed" + (level.Stage != null ? ", relay " + Markdown.Number(level.Stage.RelayOwnMeanMs) + " ms mean" : String.Empty));
                        }
                    }
                }
                finally
                {
                    await context.Stub.SetModeAsync(new StubModeBody { Mode = "Ok", DelayMs = 0 }, CancellationToken.None).ConfigureAwait(false);
                }

                result.Hypotheses.Add(CheckHypothesis(result, report.Provenance, hypothesisRate, hypothesisP95, stubDelay));
                report.Load = result;
                report.Incomplete = report.IncompleteReasons.Count > 0;
                report.Options = arguments.Used;
                report.Notes.Add(BaselinesFile.Load(context.RepositoryRoot).Describe(workload));
                report.Notes.Add("Each level runs a " + Markdown.Number(warmup) + " s warmup that is not measured, then " + Markdown.Number(duration) + " s measured; in-flight requests finish after the deadline.");
                report.Notes.Add("The bench relay settings raise the per-server and per-device push limits so the load test measures delivery, not the limiter.");
                report.Notes.Add("Client latency includes loopback and Docker's port forwarding, so it overstates the relay's own time; the relay column comes from its histograms.");
                report.FinishedUtc = DateTime.UtcNow;
                string written = await ReportWriter.WriteAsync(report, context.ResultsDirectory, token).ConfigureAwait(false);
                Console.WriteLine("hypothesis: " + result.Hypotheses[0].Verdict + ". " + result.Hypotheses[0].Evidence);
                Console.WriteLine("report: " + written);
                if (report.Incomplete)
                {
                    Console.Error.WriteLine("Incomplete run: " + report.IncompleteReasons.Count + " setup failures. These results are not comparable.");
                    return ExitCodes.Incomplete;
                }

                return result.Levels.All(l => l.Reconciled) ? ExitCodes.Success : ExitCodes.Failure;
            }
        }

        #endregion

        #region Private-Methods

        private static async Task<LoadLevelResult> RunLevelAsync(BenchmarkContext context, LoadOperation operation, string mode, int rate, double duration, double warmup, int workers, int maxInFlight, int batch, int settleMs, CancellationToken token)
        {
            StubStats stubBefore = await context.Stub.GetStatsAsync(token).ConfigureAwait(false);
            List<OperationResult> warm = new List<OperationResult>();
            if (warmup > 0) warm = await RunAsync(mode, rate, warmup, workers, maxInFlight, "warmup", operation, token).ConfigureAwait(false);

            PrometheusSnapshot? scrapeBefore = await PrometheusSnapshot.ScrapeAsync(context.Http, context.MetricsUrl, context.MetricsHost, token).ConfigureAwait(false);
            List<OperationResult> measured = await RunAsync(mode, rate, duration, workers, maxInFlight, "measured", operation, token).ConfigureAwait(false);
            if (settleMs > 0) await Task.Delay(settleMs, token).ConfigureAwait(false);
            PrometheusSnapshot? scrapeAfter = await PrometheusSnapshot.ScrapeAsync(context.Http, context.MetricsUrl, context.MetricsHost, token).ConfigureAwait(false);
            StubStats stubAfter = await context.Stub.GetStatsAsync(token).ConfigureAwait(false);

            LoadLevelResult level = new LoadLevelResult { Mode = mode, TargetRate = rate, Workers = mode == "closed" ? workers : 0, Batch = batch };
            long first = measured.Count > 0 ? measured.Min(r => r.ScheduledTicks) : 0;
            long last = measured.Count > 0 ? measured.Max(r => r.EndTicks) : 0;
            level.MeasuredSeconds = LatencyStats.Round(Math.Max(duration, (last - first) / (double)Stopwatch.Frequency));
            // A closed loop that falls behind sends fewer requests than scheduled; that shows in the achieved rate, not as errors.
            level.Scheduled = measured.Count;
            level.Completed = measured.Count(r => !r.Skipped);
            level.Skipped = measured.Count(r => r.Skipped);
            level.Succeeded = measured.Count(r => r.Success);
            level.Failed = level.Scheduled - level.Succeeded;
            foreach (IGrouping<string, OperationResult> group in measured.Where(r => !r.Success).GroupBy(r => r.ErrorKind ?? "unknown"))
            {
                level.ErrorsByKind[group.Key] = group.Count();
            }

            level.Throughput = LatencyStats.Round(level.Succeeded / level.MeasuredSeconds);
            level.MessagesPerSecond = LatencyStats.Round(measured.Sum(r => r.Accepted) / level.MeasuredSeconds);
            level.AchievedRatio = LatencyStats.Round(level.Throughput / rate);
            level.ErrorRate = level.Scheduled > 0 ? LatencyStats.Round((double)level.Failed / level.Scheduled) : 0;
            List<double> samples = measured.Where(r => r.Success).OrderBy(r => r.EndTicks).Select(r => LatencyStats.Round(mode == "open" ? r.FromScheduledMs : r.FromStartMs)).ToList();
            level.Latency = LatencyStats.From(samples);
            level.Samples = samples;
            level.LateSends = mode == "open" ? measured.Count(r => !r.Skipped && r.LagMs > 5) : 0;
            if (scrapeBefore != null && scrapeAfter != null) level.Stage = StageBreakdown.Between(scrapeBefore, scrapeAfter);
            level.ProviderMessages = stubAfter.Messages - stubBefore.Messages;
            level.AcceptedMessages = warm.Sum(r => r.Accepted) + measured.Sum(r => r.Accepted);
            level.Reconciled = level.ProviderMessages == level.AcceptedMessages;
            return level;
        }

        private static Task<List<OperationResult>> RunAsync(string mode, int rate, double seconds, int workers, int maxInFlight, string tag, LoadOperation operation, CancellationToken token)
        {
            if (mode == "open") return RateLoop.OpenAsync(rate, seconds, maxInFlight, tag, operation.SendAsync, null, token);
            return RateLoop.ClosedAsync(rate, seconds, workers, tag, operation.SendAsync, token);
        }

        private static HypothesisCheck CheckHypothesis(LoadResult result, Provenance provenance, int rate, double p95Limit, int stubDelay)
        {
            HypothesisCheck check = new HypothesisCheck { Statement = Hypothesis };
            check.Caveat = "Measured on " + provenance.Cpu + " (" + provenance.Cores + " logical processors) under Docker, not on a t4g.micro. The EC2 number is still to be measured.";
            LoadLevelResult? level = result.Levels.FirstOrDefault(l => l.Mode == "open" && l.TargetRate == rate);
            if (level == null)
            {
                check.Verdict = "Inconclusive";
                check.Evidence = "No open loop level at " + rate + " pushes a second was run.";
                return check;
            }

            if (stubDelay != 0)
            {
                check.Verdict = "Inconclusive";
                check.Evidence = "The stub added " + stubDelay + " ms to every send, so the client latency is not relay time.";
                return check;
            }

            bool sustained = level.ErrorRate == 0 && level.AchievedRatio >= 0.98;
            bool fast = level.Latency.Count > 0 && level.Latency.P95 < p95Limit;
            check.Verdict = sustained && fast ? "Supported (local)" : "Refuted (local)";
            check.Evidence = "Open loop at " + rate + "/s: " + Markdown.Number(level.Throughput) + "/s achieved, " + Markdown.Percent(level.ErrorRate) + " errors, client p95 "
                + Markdown.Number(level.Latency.P95) + " ms (limit " + Markdown.Number(p95Limit) + " ms; the client time includes the relay time)"
                + (level.Stage != null ? ", relay mean " + Markdown.Number(level.Stage.RelayOwnMeanMs) + " ms, " + Markdown.Number(level.Stage.CpuMsPer1kRequests) + " CPU ms per 1000 pushes" : String.Empty) + ".";
            return check;
        }

        #endregion
    }
}

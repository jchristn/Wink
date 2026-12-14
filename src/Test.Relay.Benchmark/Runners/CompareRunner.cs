namespace Test.Relay.Benchmark.Runners
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Relay.Benchmark.Metrics;
    using Test.Relay.Benchmark.Reporting;

    /// <summary>
    /// The compare command, the regression gate. Pairs two reports of the same kind item by item. A quality metric regresses
    /// when it drops by more than the tolerance and a paired bootstrap interval of the difference lies entirely below zero.
    /// Delivery reports are also strict by default: the suite is deterministic, so any probe that passed in the baseline
    /// and fails in the candidate is a regression on its own. Latency regresses when p95 grows by more than the latency
    /// tolerance and the bootstrap interval of the p95 difference lies entirely above zero. Mismatched item sets fail
    /// unless --allow-partial is given. Exit 1 on regression.
    /// </summary>
    public static class CompareRunner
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
            string? baselinePath = arguments.GetOptional("baseline");
            string? candidatePath = arguments.GetOptional("candidate");
            CompareOptions options = new CompareOptions
            {
                Tolerance = arguments.GetDouble("tolerance", 0.01, 0, 1),
                Alpha = arguments.GetDouble("alpha", 0.05, 0.0001, 0.5),
                LatencyTolerance = arguments.GetDouble("latency-tolerance", 0.2, 0, 100),
                AllowPartial = arguments.GetBool("allow-partial", false),
                Strict = arguments.GetBool("strict", true),
                Resamples = arguments.GetInt("resamples", Bootstrap.DefaultResamples, 100, 100000),
                Seed = arguments.GetInt("seed", Bootstrap.DefaultSeed, 0, Int32.MaxValue)
            };

            string? name = arguments.GetOptional("name");
            string? output = arguments.GetOptional("output-dir");
            arguments.EnsureNoUnknown();
            if (baselinePath == null || candidatePath == null) throw new UsageException("compare needs --baseline <report.json> and --candidate <report.json>.");
            if (name != null && !BenchmarkContext.IsSafeLabel(name)) throw new UsageException("--name may hold only letters, digits, '.', '_', and '-'.");

            BenchmarkReport baseline = ReportWriter.Read(Path.GetFullPath(baselinePath));
            BenchmarkReport candidate = ReportWriter.Read(Path.GetFullPath(candidatePath));
            if (baseline.Kind != candidate.Kind) throw new UsageException("Cannot compare a " + baseline.Kind + " report with a " + candidate.Kind + " report.");

            ComparisonResult result = new ComparisonResult { Kind = baseline.Kind, BaselineFile = Path.GetFileName(baselinePath), CandidateFile = Path.GetFileName(candidatePath), Options = arguments.Used };
            if (baseline.Dataset != candidate.Dataset) Flag(result, "The reports are for different datasets (" + baseline.Dataset + " and " + candidate.Dataset + ").");
            if (baseline.Incomplete) Flag(result, "The baseline is an incomplete run and is not comparable.");
            if (candidate.Incomplete) Flag(result, "The candidate is an incomplete run and is not comparable.");

            if (baseline.Kind == "delivery") CompareDelivery(baseline, candidate, options, result);
            else if (baseline.Kind == "load") CompareLoad(baseline, candidate, options, result);
            else if (baseline.Kind == "resilience") CompareResilience(baseline, candidate, options, result);
            else throw new UsageException("Unknown report kind '" + baseline.Kind + "'.");

            if ((result.MissingInBaseline.Count > 0 || result.MissingInCandidate.Count > 0) && !options.AllowPartial)
                Flag(result, "The item sets differ: " + result.MissingInCandidate.Count + " only in the baseline, " + result.MissingInBaseline.Count + " only in the candidate. Pass --allow-partial to compare the common items.");

            result.Regression = result.Regressions.Count > 0;
            string directory = output != null ? Path.GetFullPath(output) : Path.GetDirectoryName(Path.GetFullPath(candidatePath)) ?? ".";
            string baseName = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-compare-" + (name ?? candidate.Kind + "-" + candidate.Dataset);
            string markdown = Render(result);
            Directory.CreateDirectory(directory);
            await File.WriteAllTextAsync(Path.Combine(directory, baseName + ".md"), markdown, ReportWriter.Utf8, token).ConfigureAwait(false);
            await File.WriteAllTextAsync(Path.Combine(directory, baseName + ".json"), JsonSerializer.Serialize(result, BenchmarkJson.Indented) + "\n", ReportWriter.Utf8, token).ConfigureAwait(false);

            Console.WriteLine(markdown);
            Console.WriteLine("comparison: " + Path.Combine(directory, baseName + ".md"));
            Console.WriteLine(result.Regression ? "RESULT: regression" : "RESULT: no regression");
            return result.Regression ? ExitCodes.Failure : ExitCodes.Success;
        }

        #endregion

        #region Private-Methods

        private static void CompareDelivery(BenchmarkReport baseline, BenchmarkReport candidate, CompareOptions options, ComparisonResult result)
        {
            Dictionary<string, ProbeOutcome> a = (baseline.Delivery?.Probes ?? new List<ProbeOutcome>()).ToDictionary(p => p.Corpus + "/" + p.ProbeId, StringComparer.Ordinal);
            Dictionary<string, ProbeOutcome> b = (candidate.Delivery?.Probes ?? new List<ProbeOutcome>()).ToDictionary(p => p.Corpus + "/" + p.ProbeId, StringComparer.Ordinal);
            result.MissingInCandidate = a.Keys.Where(k => !b.ContainsKey(k)).OrderBy(k => k, StringComparer.Ordinal).ToList();
            result.MissingInBaseline = b.Keys.Where(k => !a.ContainsKey(k)).OrderBy(k => k, StringComparer.Ordinal).ToList();
            List<string> keys = a.Keys.Where(b.ContainsKey).OrderBy(k => k, StringComparer.Ordinal).ToList();

            PairedRow(result, "pass rate (all)", keys.Select(k => a[k].Score).ToArray(), keys.Select(k => b[k].Score).ToArray(), options);
            foreach (string type in keys.Select(k => a[k].Type).Distinct(StringComparer.Ordinal).OrderBy(t => t, StringComparer.Ordinal))
            {
                List<string> typed = keys.Where(k => a[k].Type == type).ToList();
                PairedRow(result, "pass rate, type " + type + (typed.Count < 20 ? " (indicative)" : String.Empty), typed.Select(k => a[k].Score).ToArray(), typed.Select(k => b[k].Score).ToArray(), options);
            }

            int misA = baseline.Delivery?.Summary.Misroutes ?? 0;
            int misB = candidate.Delivery?.Summary.Misroutes ?? 0;
            Row(result, "misroutes", misA, misB, options.Strict && misB > misA, "any new misroute is a regression in strict mode");
            int payA = baseline.Delivery?.Summary.PayloadMismatches ?? 0;
            int payB = candidate.Delivery?.Summary.PayloadMismatches ?? 0;
            Row(result, "payload mismatches", payA, payB, options.Strict && payB > payA, "any new mismatch is a regression in strict mode");

            foreach (string key in keys)
            {
                if (a[key].Passed && !b[key].Passed)
                {
                    string message = "probe " + key + " (" + b[key].Type + ") passed in the baseline and fails now: " + String.Join("; ", b[key].Failures);
                    if (options.Strict) result.Regressions.Add(message);
                    result.Rows.Add(new ComparisonRow { Metric = "probe " + key, Baseline = "pass", Candidate = "fail", Delta = "-1", Regressed = options.Strict, Note = String.Join("; ", b[key].Failures) });
                }
                else if (!a[key].Passed && b[key].Passed)
                {
                    result.Rows.Add(new ComparisonRow { Metric = "probe " + key, Baseline = "fail", Candidate = "pass", Delta = "+1", Note = "fixed" });
                }
            }
        }

        private static void CompareLoad(BenchmarkReport baseline, BenchmarkReport candidate, CompareOptions options, ComparisonResult result)
        {
            Dictionary<string, LoadLevelResult> a = (baseline.Load?.Levels ?? new List<LoadLevelResult>()).ToDictionary(LevelKey, StringComparer.Ordinal);
            Dictionary<string, LoadLevelResult> b = (candidate.Load?.Levels ?? new List<LoadLevelResult>()).ToDictionary(LevelKey, StringComparer.Ordinal);
            result.MissingInCandidate = a.Keys.Where(k => !b.ContainsKey(k)).ToList();
            result.MissingInBaseline = b.Keys.Where(k => !a.ContainsKey(k)).ToList();
            if (baseline.Provenance.Machine != candidate.Provenance.Machine || baseline.Provenance.Cpu != candidate.Provenance.Cpu)
                result.Rows.Add(new ComparisonRow { Metric = "machine", Baseline = baseline.Provenance.Cpu, Candidate = candidate.Provenance.Cpu, Note = "Latency is only comparable on the same machine." });

            foreach (string key in a.Keys.Where(b.ContainsKey))
            {
                LoadLevelResult x = a[key];
                LoadLevelResult y = b[key];
                ConfidenceInterval p95 = Bootstrap.PercentileDifference(x.Samples.ToArray(), y.Samples.ToArray(), 0.95, options.Resamples, options.Seed, options.Alpha);
                bool slower = y.Latency.P95 > x.Latency.P95 * (1 + options.LatencyTolerance) && p95.Lower > 0;
                result.Rows.Add(new ComparisonRow
                {
                    Metric = key + " p95 ms",
                    Baseline = Markdown.Number(x.Latency.P95),
                    Candidate = Markdown.Number(y.Latency.P95),
                    Delta = Signed(y.Latency.P95 - x.Latency.P95),
                    Interval = "[" + Signed(p95.Lower) + ", " + Signed(p95.Upper) + "]",
                    Regressed = slower,
                    Note = "regresses past +" + Markdown.Percent(options.LatencyTolerance) + " with the interval above zero"
                });
                if (slower) result.Regressions.Add(key + ": p95 " + Markdown.Number(x.Latency.P95) + " ms to " + Markdown.Number(y.Latency.P95) + " ms");

                Row(result, key + " error rate", x.ErrorRate, y.ErrorRate, y.ErrorRate - x.ErrorRate > options.Tolerance, "regresses when it grows by more than " + Markdown.Number(options.Tolerance));
                Row(result, key + " achieved per second", x.Throughput, y.Throughput, y.Throughput < x.Throughput * (1 - options.LatencyTolerance), "regresses when it drops by more than " + Markdown.Percent(options.LatencyTolerance));
                if (!y.Reconciled)
                {
                    result.Regressions.Add(key + ": accepted pushes and provider messages do not reconcile");
                    result.Rows.Add(new ComparisonRow { Metric = key + " reconciled", Baseline = x.Reconciled ? "yes" : "no", Candidate = "no", Regressed = true });
                }
            }
        }

        private static void CompareResilience(BenchmarkReport baseline, BenchmarkReport candidate, CompareOptions options, ComparisonResult result)
        {
            Dictionary<string, ResilienceScenarioResult> a = (baseline.Resilience?.Scenarios ?? new List<ResilienceScenarioResult>()).ToDictionary(s => s.Name, StringComparer.Ordinal);
            Dictionary<string, ResilienceScenarioResult> b = (candidate.Resilience?.Scenarios ?? new List<ResilienceScenarioResult>()).ToDictionary(s => s.Name, StringComparer.Ordinal);
            result.MissingInCandidate = a.Keys.Where(k => !b.ContainsKey(k)).ToList();
            result.MissingInBaseline = b.Keys.Where(k => !a.ContainsKey(k)).ToList();
            foreach (string key in a.Keys.Where(b.ContainsKey))
            {
                ResilienceScenarioResult x = a[key];
                ResilienceScenarioResult y = b[key];
                bool broke = x.Passed && !y.Passed;
                result.Rows.Add(new ComparisonRow { Metric = key + " result", Baseline = x.Passed ? "pass" : "fail", Candidate = y.Passed ? "pass" : "fail", Regressed = broke, Note = String.Join("; ", y.Failures) });
                if (broke) result.Regressions.Add(key + ": passed in the baseline and fails now: " + String.Join("; ", y.Failures));

                double xr = x.RecoverySeconds ?? Double.PositiveInfinity;
                double yr = y.RecoverySeconds ?? Double.PositiveInfinity;
                bool slower = yr > xr * (1 + options.LatencyTolerance) && yr - xr > 1;
                result.Rows.Add(new ComparisonRow
                {
                    Metric = key + " recovery s",
                    Baseline = x.RecoverySeconds.HasValue ? Markdown.Number(xr) : "none",
                    Candidate = y.RecoverySeconds.HasValue ? Markdown.Number(yr) : "none",
                    Delta = x.RecoverySeconds.HasValue && y.RecoverySeconds.HasValue ? Signed(yr - xr) : String.Empty,
                    Regressed = slower,
                    Note = "regresses past +" + Markdown.Percent(options.LatencyTolerance) + " and more than 1 s"
                });
                if (slower) result.Regressions.Add(key + ": recovery took " + (y.RecoverySeconds.HasValue ? Markdown.Number(yr) + " s" : "forever") + " against " + Markdown.Number(xr) + " s");
                Row(result, key + " 5xx answers", x.ServerErrors, y.ServerErrors, y.ServerErrors > x.ServerErrors, "any new 5xx is a regression");
            }
        }

        private static void PairedRow(ComparisonResult result, string metric, double[] baseline, double[] candidate, CompareOptions options)
        {
            if (baseline.Length < 1) return;
            double a = baseline.Average();
            double b = candidate.Average();
            ConfidenceInterval interval = Bootstrap.PairedDifference(baseline, candidate, options.Resamples, options.Seed, options.Alpha);
            bool regressed = b - a < -options.Tolerance && interval.Upper < 0;
            result.Rows.Add(new ComparisonRow
            {
                Metric = metric,
                Baseline = Markdown.Number(a),
                Candidate = Markdown.Number(b),
                Delta = Signed(b - a),
                Interval = "[" + Signed(interval.Lower) + ", " + Signed(interval.Upper) + "]",
                Regressed = regressed,
                Note = "regresses past -" + Markdown.Number(options.Tolerance) + " with the interval below zero"
            });

            if (regressed) result.Regressions.Add(metric + " dropped from " + Markdown.Number(a) + " to " + Markdown.Number(b));
        }

        private static void Row(ComparisonResult result, string metric, double baseline, double candidate, bool regressed, string note)
        {
            result.Rows.Add(new ComparisonRow { Metric = metric, Baseline = Markdown.Number(baseline), Candidate = Markdown.Number(candidate), Delta = Signed(candidate - baseline), Regressed = regressed, Note = note });
            if (regressed) result.Regressions.Add(metric + ": " + Markdown.Number(baseline) + " to " + Markdown.Number(candidate));
        }

        private static void Flag(ComparisonResult result, string message)
        {
            result.Regressions.Add(message);
        }

        private static string LevelKey(LoadLevelResult level)
        {
            return level.Mode + " " + level.TargetRate.ToString(CultureInfo.InvariantCulture) + "/s";
        }

        private static string Signed(double value)
        {
            return (value >= 0 ? "+" : String.Empty) + Markdown.Number(value);
        }

        private static string Render(ComparisonResult result)
        {
            StringBuilder md = new StringBuilder();
            md.Append("# Comparison: ").Append(result.Kind).Append("\n\n");
            md.Append("Baseline `").Append(result.BaselineFile).Append("`, candidate `").Append(result.CandidateFile).Append("`.\n\n");
            md.Append(Markdown.Table(new string[] { "Metric", "Baseline", "Candidate", "Delta", "95% interval", "Regressed", "Note" },
                result.Rows.Select(r => (IReadOnlyList<string>)new string[] { r.Metric, r.Baseline, r.Candidate, r.Delta, r.Interval, r.Regressed ? "YES" : "no", r.Note })));
            if (result.MissingInCandidate.Count > 0) md.Append("Only in the baseline: ").Append(String.Join(", ", result.MissingInCandidate)).Append("\n\n");
            if (result.MissingInBaseline.Count > 0) md.Append("Only in the candidate: ").Append(String.Join(", ", result.MissingInBaseline)).Append("\n\n");
            md.Append("## Regressions\n\n");
            if (result.Regressions.Count < 1) md.Append("None.\n\n");
            foreach (string regression in result.Regressions) md.Append("- ").Append(regression).Append('\n');
            md.Append('\n');
            md.Append(result.Regression ? "RESULT: regression\n" : "RESULT: no regression\n");
            return md.ToString();
        }

        #endregion
    }
}

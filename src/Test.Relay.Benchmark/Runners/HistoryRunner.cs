namespace Test.Relay.Benchmark.Runners
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Relay.Benchmark.Reporting;

    /// <summary>
    /// The history command: one table per kind and dataset with the headline metric of every round side by side, per probe
    /// type or level, the net change from the first round to the last, and the published baselines. Round selectors are run
    /// labels or UTC timestamp prefixes; without --rounds every label is a round, oldest first.
    /// </summary>
    public static class HistoryRunner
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
            string? roundsOption = arguments.GetOptional("rounds");
            string? resultsOption = arguments.GetOptional("results-dir");
            arguments.EnsureNoUnknown();
            string? root = RepositoryPaths.FindRoot();
            if (resultsOption == null && root == null) throw new UsageException("Pass --results-dir, or run from inside the repository.");
            string directory = Path.GetFullPath(resultsOption ?? Path.Combine(root!, "benchmarks", "results"));
            if (!Directory.Exists(directory)) throw new UsageException("No results folder at " + directory + ".");

            Dictionary<string, BenchmarkReport> reports = new Dictionary<string, BenchmarkReport>(StringComparer.Ordinal);
            foreach (string file in Directory.GetFiles(directory, "*.json").OrderBy(f => f, StringComparer.Ordinal))
            {
                string name = Path.GetFileName(file);
                if (name.Contains("-compare-", StringComparison.Ordinal) || name.EndsWith("-history.json", StringComparison.Ordinal)) continue;
                try
                {
                    reports[name] = ReportWriter.Read(file);
                }
                catch (InvalidDataException)
                {
                }
            }

            List<HistoryRound> rounds = new List<HistoryRound>();
            if (roundsOption != null)
            {
                foreach (string entry in roundsOption.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    int equals = entry.IndexOf('=');
                    if (equals < 1) throw new UsageException("--rounds entries look like R1=<label or UTC timestamp prefix>.");
                    rounds.Add(new HistoryRound { Name = entry.Substring(0, equals), Selector = entry.Substring(equals + 1) });
                }
            }
            else
            {
                foreach (string label in reports.Values.Where(r => r.Label != null).OrderBy(r => r.StartedUtc).Select(r => r.Label!).Distinct(StringComparer.Ordinal))
                {
                    rounds.Add(new HistoryRound { Name = label, Selector = label });
                }
            }

            if (rounds.Count < 1) throw new UsageException("No rounds: pass --rounds R1=<label>,R2=<label>, or run with --label first.");
            foreach (HistoryRound round in rounds)
            {
                foreach (KeyValuePair<string, BenchmarkReport> pair in reports.OrderBy(p => p.Value.StartedUtc))
                {
                    bool matches = pair.Value.Label == round.Selector || pair.Key.StartsWith(round.Selector, StringComparison.Ordinal);
                    if (!matches) continue;
                    string key = pair.Value.Kind + " " + pair.Value.Dataset;
                    round.Reports[key] = pair.Value;
                    round.Files[key] = pair.Key;
                }
            }

            BaselinesFile baselines = BaselinesFile.Load(root);
            StringBuilder md = new StringBuilder();
            md.Append("# Wink relay benchmark history\n\n");
            md.Append("Rounds: ").Append(String.Join(", ", rounds.Select(r => r.Name + " = " + r.Selector))).Append(".\n\n");
            foreach (string key in rounds.SelectMany(r => r.Reports.Keys).Distinct(StringComparer.Ordinal).OrderBy(k => k, StringComparer.Ordinal))
            {
                string kind = key.Substring(0, key.IndexOf(' '));
                string dataset = key.Substring(key.IndexOf(' ') + 1);
                md.Append("## ").Append(kind).Append(", ").Append(dataset).Append("\n\n");
                if (kind == "delivery") Delivery(md, rounds, key);
                else if (kind == "load") Load(md, rounds, key);
                else if (kind == "resilience") Resilience(md, rounds, key);
                md.Append(baselines.Describe(dataset)).Append("\n\n");
                foreach (HistoryRound round in rounds.Where(r => r.Files.ContainsKey(key))) md.Append("- ").Append(round.Name).Append(": `").Append(round.Files[key]).Append("`\n");
                md.Append('\n');
            }

            string path = Path.Combine(directory, DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-history.md");
            await File.WriteAllTextAsync(path, md.ToString(), ReportWriter.Utf8, token).ConfigureAwait(false);
            Console.WriteLine(md.ToString());
            Console.WriteLine("history: " + path);
            return ExitCodes.Success;
        }

        #endregion

        #region Private-Methods

        private static void Delivery(StringBuilder md, List<HistoryRound> rounds, string key)
        {
            List<string> types = rounds.Where(r => r.Reports.ContainsKey(key)).SelectMany(r => r.Reports[key].Delivery?.ByType ?? new List<GroupSummary>()).Select(g => g.Group).Distinct(StringComparer.Ordinal).OrderBy(t => t, StringComparer.Ordinal).ToList();
            List<IReadOnlyList<string>> rows = new List<IReadOnlyList<string>>();
            rows.Add(Row("all probes (pass rate)", rounds, key, r => r.Delivery?.Summary.PassRate.Value, r => r.Delivery?.Summary.Probes ?? 0));
            rows.Add(Row("correct-route rate", rounds, key, r => r.Delivery?.Summary.CorrectRouteRate, r => r.Delivery?.Summary.ExpectedDeliveries ?? 0));
            rows.Add(Row("negative rejection rate", rounds, key, r => r.Delivery?.Summary.NegativeRejectionRate, r => r.Delivery?.Summary.NegativeProbes ?? 0));
            foreach (string type in types)
            {
                rows.Add(Row("type " + type, rounds, key, r => r.Delivery?.ByType.FirstOrDefault(g => g.Group == type)?.PassRate, r => r.Delivery?.ByType.FirstOrDefault(g => g.Group == type)?.Probes ?? 0));
            }

            md.Append(Markdown.Table(Headers(rounds, "Metric"), rows));
            md.Append("Types with fewer than 20 probes are indicative.\n\n");
        }

        private static void Load(StringBuilder md, List<HistoryRound> rounds, string key)
        {
            List<string> levels = rounds.Where(r => r.Reports.ContainsKey(key)).SelectMany(r => r.Reports[key].Load?.Levels ?? new List<LoadLevelResult>()).Select(LevelKey).Distinct(StringComparer.Ordinal).ToList();
            List<IReadOnlyList<string>> rows = new List<IReadOnlyList<string>>();
            foreach (string level in levels)
            {
                rows.Add(Row(level + " p95 ms", rounds, key, r => r.Load?.Levels.FirstOrDefault(l => LevelKey(l) == level)?.Latency.P95, r => r.Load?.Levels.FirstOrDefault(l => LevelKey(l) == level)?.Succeeded ?? 0));
                rows.Add(Row(level + " achieved/s", rounds, key, r => r.Load?.Levels.FirstOrDefault(l => LevelKey(l) == level)?.Throughput, r => r.Load?.Levels.FirstOrDefault(l => LevelKey(l) == level)?.Succeeded ?? 0));
            }

            md.Append(Markdown.Table(Headers(rounds, "Level"), rows));
            md.Append("Latency is only comparable between rounds run on the same machine.\n\n");
        }

        private static void Resilience(StringBuilder md, List<HistoryRound> rounds, string key)
        {
            List<string> names = rounds.Where(r => r.Reports.ContainsKey(key)).SelectMany(r => r.Reports[key].Resilience?.Scenarios ?? new List<ResilienceScenarioResult>()).Select(s => s.Name).Distinct(StringComparer.Ordinal).ToList();
            List<IReadOnlyList<string>> rows = new List<IReadOnlyList<string>>();
            foreach (string name in names)
            {
                rows.Add(Row(name + " passed (1 or 0)", rounds, key, r => Passed(r, name), r => 1));
                rows.Add(Row(name + " recovery s", rounds, key, r => r.Resilience?.Scenarios.FirstOrDefault(s => s.Name == name)?.RecoverySeconds, r => 1));
            }

            md.Append(Markdown.Table(Headers(rounds, "Scenario"), rows));
        }

        private static double? Passed(BenchmarkReport report, string name)
        {
            ResilienceScenarioResult? scenario = report.Resilience?.Scenarios.FirstOrDefault(s => s.Name == name);
            if (scenario == null) return null;
            return scenario.Passed ? 1 : 0;
        }

        private static IReadOnlyList<string> Headers(List<HistoryRound> rounds, string first)
        {
            List<string> headers = new List<string> { first };
            headers.AddRange(rounds.Select(r => r.Name));
            headers.Add("Net change");
            headers.Add("Items (latest)");
            return headers;
        }

        private static IReadOnlyList<string> Row(string metric, List<HistoryRound> rounds, string key, Func<BenchmarkReport, double?> value, Func<BenchmarkReport, int> count)
        {
            List<string> cells = new List<string> { metric };
            double? first = null;
            double? last = null;
            int items = 0;
            foreach (HistoryRound round in rounds)
            {
                BenchmarkReport? report;
                double? v = round.Reports.TryGetValue(key, out report) ? value(report) : null;
                cells.Add(v.HasValue ? Markdown.Number(v.Value) + (report!.Incomplete ? " (incomplete)" : String.Empty) : "n/a");
                if (v.HasValue)
                {
                    if (!first.HasValue) first = v;
                    last = v;
                    items = count(report!);
                }
            }

            cells.Add(first.HasValue && last.HasValue ? ((last.Value - first.Value) >= 0 ? "+" : String.Empty) + Markdown.Number(last.Value - first.Value) : "n/a");
            cells.Add(Markdown.Integer(items) + (items < 20 && metric.StartsWith("type ", StringComparison.Ordinal) ? " (indicative)" : String.Empty));
            return cells;
        }

        private static string LevelKey(LoadLevelResult level)
        {
            return level.Mode + " " + level.TargetRate.ToString(CultureInfo.InvariantCulture) + "/s";
        }

        #endregion
    }
}

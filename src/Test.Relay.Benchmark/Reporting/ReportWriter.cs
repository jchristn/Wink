namespace Test.Relay.Benchmark.Reporting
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

    /// <summary>
    /// Writes a report as JSON and Markdown with the same base name,
    /// &lt;yyyyMMdd-HHmmss UTC&gt;-&lt;kind&gt;-&lt;dataset&gt;[-&lt;label&gt;], in UTF-8 without a byte order mark.
    /// </summary>
    public static class ReportWriter
    {
        #region Public-Members

        /// <summary>
        /// UTF-8 without a byte order mark.
        /// </summary>
        public static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        #endregion

        #region Public-Methods

        /// <summary>
        /// Base file name of a report.
        /// </summary>
        /// <param name="report">Report.</param>
        /// <returns>Base name without extension.</returns>
        public static string BaseName(BenchmarkReport report)
        {
            string name = report.StartedUtc.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-" + report.Kind + "-" + report.Dataset;
            return report.Label == null ? name : name + "-" + report.Label;
        }

        /// <summary>
        /// Write both files.
        /// </summary>
        /// <param name="report">Report.</param>
        /// <param name="directory">Folder.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Path of the JSON file.</returns>
        public static async Task<string> WriteAsync(BenchmarkReport report, string directory, CancellationToken token)
        {
            Directory.CreateDirectory(directory);
            string basePath = Path.Combine(directory, BaseName(report));
            await File.WriteAllTextAsync(basePath + ".json", JsonSerializer.Serialize(report, BenchmarkJson.Indented) + "\n", Utf8, token).ConfigureAwait(false);
            await File.WriteAllTextAsync(basePath + ".md", Render(report), Utf8, token).ConfigureAwait(false);
            return basePath + ".json";
        }

        /// <summary>
        /// Read a report.
        /// </summary>
        /// <param name="path">JSON file.</param>
        /// <returns>Report.</returns>
        /// <exception cref="FileNotFoundException">Thrown when the file does not exist.</exception>
        /// <exception cref="InvalidDataException">Thrown when the file is not a report.</exception>
        public static BenchmarkReport Read(string path)
        {
            if (!File.Exists(path)) throw new FileNotFoundException("Report not found: " + path, path);
            try
            {
                BenchmarkReport? report = JsonSerializer.Deserialize<BenchmarkReport>(File.ReadAllText(path, Encoding.UTF8), BenchmarkJson.Indented);
                if (report == null || String.IsNullOrEmpty(report.Kind)) throw new InvalidDataException(path + " is not a benchmark report.");
                return report;
            }
            catch (JsonException ex)
            {
                throw new InvalidDataException(path + " is not a benchmark report: " + ex.Message, ex);
            }
        }

        /// <summary>
        /// Render the Markdown report.
        /// </summary>
        /// <param name="report">Report.</param>
        /// <returns>Markdown.</returns>
        public static string Render(BenchmarkReport report)
        {
            StringBuilder md = new StringBuilder();
            md.Append("# Wink relay benchmark: ").Append(report.Kind).Append(", ").Append(report.Dataset);
            if (report.Label != null) md.Append(" (").Append(report.Label).Append(')');
            md.Append("\n\n");
            if (report.Incomplete)
            {
                md.Append("**Incomplete run: ").Append(report.IncompleteReasons.Count).Append(" setup failures. These results are not comparable.**\n\n");
                foreach (string reason in report.IncompleteReasons) md.Append("- ").Append(reason).Append('\n');
                md.Append('\n');
            }

            RenderProvenance(md, report);
            if (report.Delivery != null) RenderDelivery(md, report.Delivery);
            if (report.Load != null) RenderLoad(md, report.Load);
            if (report.Resilience != null) RenderResilience(md, report.Resilience);

            if (report.Notes.Count > 0)
            {
                md.Append("## Notes\n\n");
                foreach (string note in report.Notes) md.Append("- ").Append(note).Append('\n');
                md.Append('\n');
            }

            md.Append("## Options\n\n");
            md.Append(Markdown.Table(new string[] { "Option", "Value" }, report.Options.Select(o => (IReadOnlyList<string>)new string[] { "--" + o.Key, o.Value })));
            md.Append("HTTP client: ").Append(report.Http.MaxConnectionsPerServer).Append(" connections per server, ").Append(report.Http.TimeoutMs)
                .Append(" ms timeout, ").Append(report.Http.ConnectionLifetimeSeconds).Append(" s connection lifetime.\n");
            return md.ToString();
        }

        #endregion

        #region Private-Methods

        private static void RenderProvenance(StringBuilder md, BenchmarkReport report)
        {
            Provenance p = report.Provenance;
            List<IReadOnlyList<string>> rows = new List<IReadOnlyList<string>>
            {
                new string[] { "Started (UTC)", report.StartedUtc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) },
                new string[] { "Finished (UTC)", report.FinishedUtc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) },
                new string[] { "Relay", p.SutUrl + (p.RelayVersion != null ? " (version " + p.RelayVersion + ")" : String.Empty) },
                new string[] { "Expo stub", p.StubUrl },
                new string[] { "Product commit", p.ProductCommit ?? "unknown" },
                new string[] { "Harness", (p.HarnessVersion ?? "unknown") + ", commit " + (p.HarnessCommit ?? "unknown") },
                new string[] { "Machine", p.Machine + ", " + p.Os },
                new string[] { "CPU", p.Cpu + ", " + p.Cores + " logical processors" },
                new string[] { "Runtime", p.Runtime }
            };

            foreach (ImageDigest image in p.Images)
            {
                string digest = image.RepoDigests.Count > 0 ? String.Join(", ", image.RepoDigests) : "local build " + image.ImageId;
                rows.Add(new string[] { "Container " + image.Container, image.Image + ", " + digest + (image.Created != null ? ", built " + image.Created : String.Empty) });
            }

            if (p.Images.Count < 1) rows.Add(new string[] { "Containers", "not found (docker unavailable, or the stack runs elsewhere)" });
            foreach (string service in p.ExternalServices) rows.Add(new string[] { "External", service });
            if (p.Dataset != null) rows.Add(new string[] { "Dataset", p.Dataset + (p.DatasetSha256 != null ? ", sha256 " + p.DatasetSha256 : String.Empty) });
            rows.Add(new string[] { "Command line", "`" + p.CommandLine + "`" });

            md.Append("## Provenance\n\n");
            md.Append(Markdown.Table(new string[] { "Item", "Value" }, rows));
        }

        private static void RenderDelivery(StringBuilder md, DeliveryResult delivery)
        {
            DeliverySummary s = delivery.Summary;
            md.Append("## Delivery correctness\n\n");
            md.Append(Markdown.Table(new string[] { "Metric", "Value" }, new List<IReadOnlyList<string>>
            {
                new string[] { "Probes passed", s.Passed + " of " + s.Probes },
                new string[] { "Pass rate (95% CI)", Markdown.Percent(s.PassRate.Value) + " (" + Markdown.Percent(s.PassRate.Lower) + " to " + Markdown.Percent(s.PassRate.Upper) + ")" },
                new string[] { "Positive probes passed", s.PositivePassed + " of " + s.PositiveProbes },
                new string[] { "Negative probes passed (rejection rate)", s.NegativePassed + " of " + s.NegativeProbes + " (" + Markdown.Percent(s.NegativeRejectionRate) + ")" },
                new string[] { "Correct-route rate", Markdown.Percent(s.CorrectRouteRate) + " of " + s.ExpectedDeliveries + " expected messages" },
                new string[] { "Payload integrity", Markdown.Percent(s.PayloadIntegrityRate) },
                new string[] { "Misroutes", Markdown.Integer(s.Misroutes) },
                new string[] { "Duplicates", Markdown.Integer(s.Duplicates) },
                new string[] { "Payload mismatches", Markdown.Integer(s.PayloadMismatches) },
                new string[] { "Requests with no answer", Markdown.Integer(s.TransportErrors) },
                new string[] { "Latency p50 / p95 / max (ms, informational)", Markdown.Number(s.Latency.P50) + " / " + Markdown.Number(s.Latency.P95) + " / " + Markdown.Number(s.Latency.Max) }
            }));

            md.Append("### By probe type\n\n");
            md.Append(Groups(delivery.ByType));
            md.Append("### By category\n\n");
            md.Append(Groups(delivery.ByCategory));
            md.Append("Groups of fewer than 20 probes are indicative.\n\n");

            List<ProbeOutcome> failed = delivery.Probes.Where(p => !p.Passed).ToList();
            md.Append("### Failed probes\n\n");
            if (failed.Count < 1) md.Append("None.\n\n");
            else md.Append(Markdown.Table(new string[] { "Probe", "Type", "Status", "Failures" }, failed.Select(p => (IReadOnlyList<string>)new string[] { p.Corpus + "/" + p.ProbeId, p.Type, p.Status + " (expected " + p.ExpectedStatus + ")", String.Join("; ", p.Failures) })));
        }

        private static string Groups(List<GroupSummary> groups)
        {
            return Markdown.Table(new string[] { "Group", "Probes", "Passed", "Pass rate", "" }, groups.Select(g => (IReadOnlyList<string>)new string[] { g.Group, Markdown.Integer(g.Probes), Markdown.Integer(g.Passed), Markdown.Percent(g.PassRate), g.Indicative ? "indicative" : String.Empty }));
        }

        private static void RenderLoad(StringBuilder md, LoadResult load)
        {
            md.Append("## Load\n\n");
            md.Append("Latency is client-side, in milliseconds, over successful requests. Open loop measures from the scheduled send time, so a stall shows up; closed loop measures from the actual send time and hides stalls (coordinated omission). Relay time is the server-side request time minus the provider wait, from the relay's own histograms.\n\n");
            md.Append(Markdown.Table(
                new string[] { "Mode", "Target/s", "Achieved/s", "p50", "p90", "p95", "p99", "max", "Errors", "Relay ms (mean)", "Provider ms (mean)", "CPU ms per 1k", "Reconciled" },
                load.Levels.Select(l => (IReadOnlyList<string>)new string[]
                {
                    l.Mode + (l.Workers > 0 ? " (" + l.Workers + " workers)" : String.Empty),
                    Markdown.Integer(l.TargetRate),
                    Markdown.Number(l.Throughput),
                    Markdown.Number(l.Latency.P50),
                    Markdown.Number(l.Latency.P90),
                    Markdown.Number(l.Latency.P95),
                    Markdown.Number(l.Latency.P99),
                    Markdown.Number(l.Latency.Max),
                    l.Failed + " (" + Markdown.Percent(l.ErrorRate) + ")",
                    l.Stage != null ? Markdown.Number(l.Stage.RelayOwnMeanMs) : "n/a",
                    l.Stage != null ? Markdown.Number(l.Stage.ProviderSendMeanMs) : "n/a",
                    l.Stage != null ? Markdown.Number(l.Stage.CpuMsPer1kRequests) : "n/a",
                    l.Reconciled ? "yes" : "NO"
                })));

            foreach (LoadLevelResult level in load.Levels.Where(l => l.ErrorsByKind.Count > 0))
            {
                md.Append("Errors at ").Append(level.Mode).Append(' ').Append(level.TargetRate).Append("/s: ")
                    .Append(String.Join(", ", level.ErrorsByKind.Select(e => e.Key + " " + e.Value))).Append(".\n\n");
            }

            if (load.Hypotheses.Count > 0)
            {
                md.Append("### Hypotheses\n\n");
                md.Append(Markdown.Table(new string[] { "Hypothesis", "Verdict", "Evidence", "Caveat" }, load.Hypotheses.Select(h => (IReadOnlyList<string>)new string[] { h.Statement, h.Verdict, h.Evidence, h.Caveat })));
            }
        }

        private static void RenderResilience(StringBuilder md, ResilienceResult resilience)
        {
            md.Append("## Resilience\n\n");
            md.Append(Markdown.Table(
                new string[] { "Scenario", "Expected", "Fault outcome rate", "Provider calls in fault", "5xx", "Non-JSON errors", "Recovery (s)", "Healthy after", "Result" },
                resilience.Scenarios.Select(s => (IReadOnlyList<string>)new string[]
                {
                    s.Name,
                    s.Expected,
                    Markdown.Percent(s.FaultOutcomeRate) + " " + s.FaultOutcome,
                    Markdown.Integer(s.ProviderCalls),
                    Markdown.Integer(s.ServerErrors),
                    Markdown.Integer(s.UncleanErrors),
                    s.RecoverySeconds.HasValue ? Markdown.Number(s.RecoverySeconds.Value) : "did not recover",
                    s.HealthyAfter ? "yes" : "NO",
                    s.Passed ? "pass" : "FAIL: " + String.Join("; ", s.Failures)
                })));

            foreach (ResilienceScenarioResult scenario in resilience.Scenarios)
            {
                md.Append("### ").Append(scenario.Name).Append("\n\n");
                md.Append(Markdown.Table(
                    new string[] { "Phase", "Seconds", "Sent", "Statuses", "Outcomes", "p50 ms", "p95 ms", "max ms" },
                    scenario.Phases.Select(p => (IReadOnlyList<string>)new string[]
                    {
                        p.Phase,
                        Markdown.Number(p.Seconds),
                        Markdown.Integer(p.Sent),
                        String.Join(", ", p.Statuses.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => k.Key + ": " + k.Value)),
                        String.Join(", ", p.Outcomes.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => k.Key + ": " + k.Value)),
                        Markdown.Number(p.Latency.P50),
                        Markdown.Number(p.Latency.P95),
                        Markdown.Number(p.Latency.Max)
                    })));
            }
        }

        #endregion
    }
}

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
    using Test.Relay.Benchmark.Datasets;
    using Test.Relay.Benchmark.Metrics;
    using Test.Relay.Benchmark.Reporting;

    /// <summary>
    /// The delivery command: registers each corpus as a server, sends every probe in order, and checks the relay's answer
    /// and what reached the Expo stub (the right token, exactly once, with the exact payload) against the oracle. Its result
    /// has no wall-clock component, so it is the CI gate.
    /// </summary>
    public static class DeliveryRunner
    {
        #region Private-Members

        private static readonly HashSet<string> _MessageDataKeys = new HashSet<string>(StringComparer.Ordinal) { "EventId", "CameraId", "EventType" };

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
            string path = DatasetLoader.ResolvePath(arguments);
            int waitSeconds = arguments.GetInt("wait-timeout", 45, 5, 600);
            int seed = arguments.GetInt("seed", Bootstrap.DefaultSeed, 0, Int32.MaxValue);
            int resamples = arguments.GetInt("resamples", Bootstrap.DefaultResamples, 100, 100000);
            using (BenchmarkContext context = new BenchmarkContext(arguments, token))
            {
                arguments.EnsureNoUnknown();
                string sha;
                RelayDataset dataset = DatasetLoader.Load(path, out sha);
                List<string> errors = DatasetValidator.Validate(dataset);
                if (errors.Count > 0)
                {
                    foreach (string error in errors) Console.Error.WriteLine("dataset: " + error);
                    return ExitCodes.Failure;
                }

                string? stack = await Provisioner.CheckStackAsync(context).ConfigureAwait(false);
                if (stack != null)
                {
                    Console.Error.WriteLine(stack);
                    return ExitCodes.Failure;
                }

                BenchmarkReport report = new BenchmarkReport { Kind = "delivery", Dataset = dataset.Name, Label = context.Label, StartedUtc = DateTime.UtcNow };
                report.Http = new HttpClientSettings { MaxConnectionsPerServer = context.MaxConnections, TimeoutMs = context.TimeoutMs, ConnectionLifetimeSeconds = context.ConnectionLifetimeSeconds };
                report.Provenance = await ProvenanceCollector.CollectAsync(context, dataset.Name, sha).ConfigureAwait(false);
                string runTag = report.StartedUtc.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);

                Console.WriteLine("delivery: " + dataset.Name + ", " + dataset.Corpora.Sum(c => c.Probes.Count) + " probes, relay " + context.RelayUrl);
                Dictionary<string, ProvisionedServer> servers = new Dictionary<string, ProvisionedServer>(StringComparer.Ordinal);
                foreach (DatasetCorpus corpus in dataset.Corpora)
                {
                    List<string[]> devices = corpus.Devices.Select(d => new string[] { d.Id, d.Platform, d.Token }).ToList();
                    servers[corpus.Id] = await Provisioner.ProvisionAsync(context, "bench " + dataset.Name + "/" + corpus.Id + " " + runTag, devices, report.IncompleteReasons, token).ConfigureAwait(false);
                }

                Dictionary<string, string> refByToken = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (DatasetCorpus corpus in dataset.Corpora)
                {
                    foreach (DatasetDevice device in corpus.Devices) refByToken[device.Token] = corpus.Id + "/" + device.Id;
                }

                DeliveryResult result = new DeliveryResult();
                foreach (DatasetCorpus corpus in dataset.Corpora)
                {
                    foreach (DatasetProbe probe in corpus.Probes)
                    {
                        ProbeOutcome outcome = await RunProbeAsync(context, corpus, probe, servers, refByToken, runTag, waitSeconds, token).ConfigureAwait(false);
                        result.Probes.Add(outcome);
                        Console.WriteLine("  " + (outcome.Passed ? "pass" : "FAIL") + " " + corpus.Id + "/" + probe.Id + " " + probe.Type + (outcome.Passed ? String.Empty : ": " + String.Join("; ", outcome.Failures)));
                    }
                }

                Summarize(result, resamples, seed);
                report.Delivery = result;
                report.Incomplete = report.IncompleteReasons.Count > 0;
                report.Options = arguments.Used;
                report.Notes.Add(BaselinesFile.Load(context.RepositoryRoot).Describe(dataset.Name));
                report.Notes.Add("Probes run in dataset order; some depend on earlier ones (a gone device stays gone). The bench relay asks for receipts at once and every 5 s, so the receipt probe waits up to one interval.");
                report.FinishedUtc = DateTime.UtcNow;
                string written = await ReportWriter.WriteAsync(report, context.ResultsDirectory, token).ConfigureAwait(false);

                DeliverySummary s = result.Summary;
                Console.WriteLine("delivery: " + s.Passed + " of " + s.Probes + " probes passed (" + Markdown.Percent(s.PassRate.Value) + "), " + s.Misroutes + " misroutes, " + s.PayloadMismatches + " payload mismatches");
                Console.WriteLine("report: " + written);
                if (report.Incomplete)
                {
                    Console.Error.WriteLine("Incomplete run: " + report.IncompleteReasons.Count + " setup failures. These results are not comparable.");
                    return ExitCodes.Incomplete;
                }

                return s.Passed == s.Probes ? ExitCodes.Success : ExitCodes.Failure;
            }
        }

        #endregion

        #region Private-Methods

        private static async Task<ProbeOutcome> RunProbeAsync(BenchmarkContext context, DatasetCorpus corpus, DatasetProbe probe, Dictionary<string, ProvisionedServer> servers, Dictionary<string, string> refByToken, string runTag, int waitSeconds, CancellationToken token)
        {
            ProbeOutcome outcome = new ProbeOutcome
            {
                Corpus = corpus.Id,
                ProbeId = probe.Id,
                Type = probe.Type,
                Category = probe.Category,
                Negative = probe.Negative,
                Tamper = probe.Tamper,
                ExpectedStatus = probe.Expect.Status,
                ExpectedOutcomes = new Dictionary<string, string>(probe.Expect.Outcomes, StringComparer.Ordinal),
                ExpectedDelivered = probe.Expect.Delivered.ToList(),
                ExpectedDeliveries = probe.Expect.Delivered.Count,
                EventId = "bench_" + corpus.Id + "_" + probe.Id + "_" + runTag
            };

            ProvisionedServer server = servers[corpus.Id];
            if (server.Credentials == null)
            {
                outcome.Failures.Add("setup: the corpus server was not registered");
                return outcome;
            }

            // Resolve every device reference to the ID the relay gave it, keeping the order and any repeats.
            List<string> deviceIds = new List<string>();
            Dictionary<string, string> refByDeviceId = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string reference in probe.Devices)
            {
                string? id = Resolve(corpus, reference, servers);
                if (id == null)
                {
                    outcome.Failures.Add("setup: device '" + reference + "' was not registered");
                    return outcome;
                }

                deviceIds.Add(id);
                refByDeviceId[id] = reference;
            }

            if (probe.WaitForInactive != null)
            {
                string? waitError = await WaitForInactiveAsync(context, server, probe.WaitForInactive, waitSeconds, token).ConfigureAwait(false);
                if (waitError != null) outcome.Failures.Add(waitError);
            }

            NotificationBody body = new NotificationBody
            {
                DeviceIds = deviceIds,
                Title = probe.Title,
                Body = probe.Body,
                TimeToLiveSeconds = probe.TimeToLiveSeconds,
                Data = new NotificationDataBody { EventId = outcome.EventId, CameraId = probe.Data.CameraId, EventType = probe.Data.EventType }
            };

            TamperEnum tamper = Enum.Parse<TamperEnum>(probe.Tamper);
            RelayCall<NotificationResponseBody> call = await context.Relay.SendNotificationAsync(server.Credentials, body, tamper, token).ConfigureAwait(false);
            outcome.Status = call.StatusCode;
            outcome.PriorStatus = call.PriorStatusCode;
            outcome.LatencyMs = LatencyStats.Round(call.ElapsedMs);

            if (call.StatusCode == 0) outcome.Failures.Add("no answer: " + call.Error);
            else if (call.StatusCode != probe.Expect.Status) outcome.Failures.Add("status " + call.StatusCode + ", expected " + probe.Expect.Status);
            if (tamper == TamperEnum.ReusedNonce && call.PriorStatusCode != 200) outcome.Failures.Add("the original request of the replay answered " + call.PriorStatusCode + ", expected 200");
            if (call.StatusCode >= 400 && !call.BodyIsJson) outcome.Failures.Add("the error body is not JSON");

            if (call.StatusCode == 200 && probe.Expect.Status == 200) JudgeResults(probe, call, deviceIds, refByDeviceId, outcome);

            List<StubMessage> messages = await context.Stub.GetMessagesAsync(outcome.EventId, token).ConfigureAwait(false);
            JudgeMessages(context, corpus, probe, messages, servers, refByToken, outcome);

            outcome.Passed = outcome.Failures.Count == 0;
            outcome.Score = outcome.Passed ? 1 : 0;
            return outcome;
        }

        private static string? Resolve(DatasetCorpus corpus, string reference, Dictionary<string, ProvisionedServer> servers)
        {
            if (DatasetValidator.IsUnknown(reference)) return "rdv_benchunknown_" + reference.Substring(DatasetValidator.UnknownPrefix.Length);
            string corpusId = corpus.Id;
            string deviceId = reference;
            if (DatasetValidator.IsForeign(reference))
            {
                string[] parts = reference.Split('/');
                corpusId = parts[0];
                deviceId = parts[1];
            }

            ProvisionedServer? server;
            string? id;
            if (!servers.TryGetValue(corpusId, out server) || !server.DeviceIds.TryGetValue(deviceId, out id)) return null;
            return id;
        }

        private static async Task<string?> WaitForInactiveAsync(BenchmarkContext context, ProvisionedServer server, string deviceRef, int waitSeconds, CancellationToken token)
        {
            string? deviceId;
            if (!server.DeviceIds.TryGetValue(deviceRef, out deviceId)) return "setup: device '" + deviceRef + "' was not registered";
            Stopwatch watch = Stopwatch.StartNew();
            while (watch.Elapsed.TotalSeconds < waitSeconds)
            {
                RelayCall<DeviceListBody> list = await context.Relay.ListDevicesAsync(server.Credentials!, token).ConfigureAwait(false);
                DeviceBody? device = list.Value?.Objects.FirstOrDefault(d => d.Id == deviceId);
                if (device != null && !device.Active) return null;
                await Task.Delay(500, token).ConfigureAwait(false);
            }

            return "device '" + deviceRef + "' was still active " + waitSeconds + " s later (no receipt processed)";
        }

        private static void JudgeResults(DatasetProbe probe, RelayCall<NotificationResponseBody> call, List<string> deviceIds, Dictionary<string, string> refByDeviceId, ProbeOutcome outcome)
        {
            if (call.Value == null)
            {
                outcome.Failures.Add("the 200 answer could not be read: " + call.Error);
                return;
            }

            List<string> distinct = deviceIds.Distinct(StringComparer.Ordinal).ToList();
            if (call.Value.Results.Count != distinct.Count) outcome.Failures.Add(call.Value.Results.Count + " results for " + distinct.Count + " distinct devices");
            for (int i = 0; i < call.Value.Results.Count && i < distinct.Count; i++)
            {
                if (call.Value.Results[i].DeviceId != distinct[i])
                {
                    outcome.Failures.Add("results are not in the order sent");
                    break;
                }
            }

            foreach (string id in distinct)
            {
                string reference = refByDeviceId[id];
                List<NotificationResultBody> matches = call.Value.Results.Where(r => r.DeviceId == id).ToList();
                if (matches.Count != 1)
                {
                    outcome.Failures.Add(reference + ": " + matches.Count + " results");
                    continue;
                }

                NotificationResultBody result = matches[0];
                outcome.Outcomes[reference] = result.Outcome;
                string expected = probe.Expect.Outcomes[reference];
                if (result.Outcome != expected) outcome.Failures.Add(reference + ": " + result.Outcome + (result.Reason != null ? " (" + result.Reason + ")" : String.Empty) + ", expected " + expected);
                if (result.Outcome != "NotFound" && String.IsNullOrEmpty(result.PushId)) outcome.Failures.Add(reference + ": no push ID");
            }

            int accepted = call.Value.Results.Count(r => r.Outcome == "Accepted");
            if (call.Value.AcceptedCount != accepted) outcome.Failures.Add("AcceptedCount " + call.Value.AcceptedCount + ", but " + accepted + " results are Accepted");
        }

        private static void JudgeMessages(BenchmarkContext context, DatasetCorpus corpus, DatasetProbe probe, List<StubMessage> messages, Dictionary<string, ProvisionedServer> servers, Dictionary<string, string> refByToken, ProbeOutcome outcome)
        {
            // Token of every device the oracle expects to reach the provider, by reference.
            Dictionary<string, string> expectedTokens = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string reference in probe.Expect.Delivered) expectedTokens[corpus.Id + "/" + reference] = servers[corpus.Id].Tokens.GetValueOrDefault(reference, String.Empty);

            foreach (StubMessage message in messages)
            {
                string to = message.To ?? String.Empty;
                string fullRef = refByToken.GetValueOrDefault(to, "unregistered token " + to);
                outcome.Delivered.Add(ShortRef(corpus.Id, fullRef));
            }

            foreach (KeyValuePair<string, string> expected in expectedTokens)
            {
                List<StubMessage> copies = messages.Where(m => m.To == expected.Value).ToList();
                string reference = ShortRef(corpus.Id, expected.Key);
                if (copies.Count < 1)
                {
                    outcome.Failures.Add(reference + ": nothing reached the provider");
                    continue;
                }

                if (copies.Count > 1)
                {
                    outcome.Duplicates += copies.Count - 1;
                    outcome.Failures.Add(reference + ": " + copies.Count + " copies reached the provider");
                }

                List<string> wrong = PayloadErrors(context, probe, outcome.EventId, copies[0]);
                if (wrong.Count > 0)
                {
                    outcome.PayloadMismatches++;
                    outcome.Failures.Add(reference + ": payload " + String.Join(", ", wrong));
                }
                else if (copies.Count == 1) outcome.CorrectDeliveries++;
            }

            foreach (StubMessage message in messages)
            {
                if (expectedTokens.ContainsValue(message.To ?? String.Empty)) continue;
                outcome.Misroutes++;
                outcome.Failures.Add("misroute: a message reached " + ShortRef(corpus.Id, refByToken.GetValueOrDefault(message.To ?? String.Empty, "an unregistered token")));
            }
        }

        private static List<string> PayloadErrors(BenchmarkContext context, DatasetProbe probe, string eventId, StubMessage message)
        {
            List<string> wrong = new List<string>();
            if (message.Authorization != "Bearer " + context.ExpoToken) wrong.Add("bearer token");
            if (message.Title != probe.Title) wrong.Add("title");
            if (message.Body != probe.Body) wrong.Add("body");
            if (message.Data.GetValueOrDefault("EventId") != eventId) wrong.Add("data.EventId");
            if (message.Data.GetValueOrDefault("CameraId") != probe.Data.CameraId) wrong.Add("data.CameraId");
            if (message.Data.GetValueOrDefault("EventType") != probe.Data.EventType) wrong.Add("data.EventType");
            if (message.Data.Keys.Any(k => !_MessageDataKeys.Contains(k))) wrong.Add("data has extra fields");
            if (message.Sound != "default") wrong.Add("sound");
            if (message.Priority != "high") wrong.Add("priority");
            if (message.ChannelId != "motion") wrong.Add("channelId");
            if (message.Ttl != probe.TimeToLiveSeconds) wrong.Add("ttl");
            return wrong;
        }

        private static string ShortRef(string corpusId, string fullRef)
        {
            return fullRef.StartsWith(corpusId + "/", StringComparison.Ordinal) ? fullRef.Substring(corpusId.Length + 1) : fullRef;
        }

        private static void Summarize(DeliveryResult result, int resamples, int seed)
        {
            DeliverySummary s = result.Summary;
            List<ProbeOutcome> probes = result.Probes;
            s.Probes = probes.Count;
            s.Passed = probes.Count(p => p.Passed);
            s.PassRate = Bootstrap.Mean(probes.Select(p => p.Score).ToArray(), resamples, seed);
            s.PositiveProbes = probes.Count(p => !p.Negative);
            s.PositivePassed = probes.Count(p => !p.Negative && p.Passed);
            s.NegativeProbes = probes.Count(p => p.Negative);
            s.NegativePassed = probes.Count(p => p.Negative && p.Passed);
            s.ExpectedDeliveries = probes.Sum(p => p.ExpectedDeliveries);
            s.CorrectDeliveries = probes.Sum(p => p.CorrectDeliveries);
            s.Misroutes = probes.Sum(p => p.Misroutes);
            s.Duplicates = probes.Sum(p => p.Duplicates);
            s.PayloadMismatches = probes.Sum(p => p.PayloadMismatches);
            int routed = probes.Sum(p => p.ExpectedDelivered.Count(r => p.Delivered.Contains(r)));
            s.CorrectRouteRate = s.ExpectedDeliveries > 0 ? LatencyStats.Round((double)routed / s.ExpectedDeliveries) : 1;
            s.PayloadIntegrityRate = routed > 0 ? LatencyStats.Round((double)(routed - s.PayloadMismatches) / routed) : 1;
            s.NegativeRejectionRate = s.NegativeProbes > 0 ? LatencyStats.Round((double)s.NegativePassed / s.NegativeProbes) : 1;
            s.TransportErrors = probes.Count(p => p.Status == 0);
            s.Latency = LatencyStats.From(probes.Where(p => p.Status != 0).Select(p => p.LatencyMs));
            result.ByType = Group(probes, p => p.Type);
            result.ByCategory = Group(probes, p => p.Category);
        }

        private static List<GroupSummary> Group(List<ProbeOutcome> probes, Func<ProbeOutcome, string> key)
        {
            return probes.GroupBy(key).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => new GroupSummary
            {
                Group = g.Key,
                Probes = g.Count(),
                Passed = g.Count(p => p.Passed),
                PassRate = LatencyStats.Round((double)g.Count(p => p.Passed) / g.Count()),
                Indicative = g.Count() < 20
            }).ToList();
        }

        #endregion
    }
}

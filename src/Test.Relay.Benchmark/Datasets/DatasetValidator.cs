namespace Test.Relay.Benchmark.Datasets
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Test.Relay.Benchmark.Client;

    /// <summary>
    /// Checks a dataset against the schema's own rules: unique ids, resolvable device references, tokens whose stub marker
    /// agrees with the declared behavior, limits the relay documents, and oracles that agree with the negative flag.
    /// </summary>
    public static class DatasetValidator
    {
        #region Public-Members

        /// <summary>
        /// Device behaviors and the token marker each needs.
        /// </summary>
        public static readonly IReadOnlyDictionary<string, string?> Behaviors = new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            { "Ok", null },
            { "TicketGone", "Gone" },
            { "TicketRateLimited", "Rate" },
            { "TicketCredentials", "Creds" },
            { "ReceiptGone", "Late" }
        };

        /// <summary>
        /// Outcomes the relay can give one device.
        /// </summary>
        public static readonly HashSet<string> Outcomes = new HashSet<string>(StringComparer.Ordinal) { "Accepted", "Gone", "RateLimited", "Failed", "NotFound" };

        /// <summary>
        /// Prefix of device references that were never registered.
        /// </summary>
        public const string UnknownPrefix = "unknown:";

        #endregion

        #region Private-Members

        private static readonly Regex _IdPattern = new Regex("^[a-z0-9][a-z0-9-]{0,15}$", RegexOptions.CultureInvariant);
        private static readonly Regex _TokenPattern = new Regex("^(ExponentPushToken|ExpoPushToken)\\[[A-Za-z0-9_\\-]{1,200}\\]$", RegexOptions.CultureInvariant);
        private static readonly Regex _CameraPattern = new Regex("^[A-Za-z0-9_\\-]{1,64}$", RegexOptions.CultureInvariant);
        private static readonly HashSet<string> _Platforms = new HashSet<string>(StringComparer.Ordinal) { "Ios", "Android" };
        private static readonly HashSet<string> _EventTypes = new HashSet<string>(StringComparer.Ordinal) { "Motion", "Offline", "Online", "Test" };
        private static readonly string[] _Markers = new string[] { "Gone", "Rate", "Creds", "Late" };

        #endregion

        #region Public-Methods

        /// <summary>
        /// Validate a dataset.
        /// </summary>
        /// <param name="dataset">Dataset.</param>
        /// <returns>Errors; empty when valid.</returns>
        /// <exception cref="ArgumentNullException">Thrown when dataset is null.</exception>
        public static List<string> Validate(RelayDataset dataset)
        {
            ArgumentNullException.ThrowIfNull(dataset);
            List<string> errors = new List<string>();
            if (!Regex.IsMatch(dataset.Name ?? String.Empty, "^[a-z0-9][a-z0-9-]{0,47}$")) errors.Add("Name must be 1 to 48 lower case letters, digits, and dashes.");
            if (dataset.Corpora.Count < 1) errors.Add("The dataset has no corpora.");

            Dictionary<string, DatasetCorpus> corpora = new Dictionary<string, DatasetCorpus>(StringComparer.Ordinal);
            HashSet<string> tokens = new HashSet<string>(StringComparer.Ordinal);
            foreach (DatasetCorpus corpus in dataset.Corpora)
            {
                if (!_IdPattern.IsMatch(corpus.Id ?? String.Empty)) errors.Add("Corpus id '" + corpus.Id + "' must be 1 to 16 lower case letters, digits, and dashes.");
                if (!corpora.TryAdd(corpus.Id ?? String.Empty, corpus)) errors.Add("Corpus id '" + corpus.Id + "' is used twice.");
                if (corpus.Devices.Count < 1) errors.Add(corpus.Id + ": no devices.");
                if (corpus.Probes.Count < 1) errors.Add(corpus.Id + ": no probes.");

                HashSet<string> deviceIds = new HashSet<string>(StringComparer.Ordinal);
                foreach (DatasetDevice device in corpus.Devices)
                {
                    string where = corpus.Id + "/" + device.Id;
                    if (!_IdPattern.IsMatch(device.Id ?? String.Empty)) errors.Add(where + ": device id must be 1 to 16 lower case letters, digits, and dashes.");
                    if (!deviceIds.Add(device.Id ?? String.Empty)) errors.Add(where + ": device id is used twice.");
                    if (!_Platforms.Contains(device.Platform)) errors.Add(where + ": Platform must be Ios or Android.");
                    if (!_TokenPattern.IsMatch(device.Token ?? String.Empty)) errors.Add(where + ": Token must look like ExponentPushToken[letters, digits, '_' or '-'].");
                    if (!tokens.Add(device.Token ?? String.Empty)) errors.Add(where + ": Token is used by another device; the stub tells devices apart by token.");
                    string? marker;
                    if (!Behaviors.TryGetValue(device.Behavior, out marker))
                    {
                        errors.Add(where + ": Behavior must be one of " + String.Join(", ", Behaviors.Keys) + ".");
                        continue;
                    }

                    List<string> found = _Markers.Where(m => (device.Token ?? String.Empty).Contains(m, StringComparison.Ordinal)).ToList();
                    if (marker == null && found.Count > 0) errors.Add(where + ": Behavior Ok, but the token holds the stub marker '" + found[0] + "'.");
                    if (marker != null && (found.Count != 1 || found[0] != marker)) errors.Add(where + ": Behavior " + device.Behavior + " needs exactly the token marker '" + marker + "'.");
                }
            }

            foreach (DatasetCorpus corpus in dataset.Corpora)
            {
                HashSet<string> probeIds = new HashSet<string>(StringComparer.Ordinal);
                foreach (DatasetProbe probe in corpus.Probes) ValidateProbe(corpus, probe, corpora, probeIds, errors);
            }

            return errors;
        }

        /// <summary>
        /// Whether a device reference names another corpus's device.
        /// </summary>
        /// <param name="reference">Device reference.</param>
        /// <returns>True for "corpus/device".</returns>
        public static bool IsForeign(string reference)
        {
            return reference.Contains('/', StringComparison.Ordinal);
        }

        /// <summary>
        /// Whether a device reference names a device that was never registered.
        /// </summary>
        /// <param name="reference">Device reference.</param>
        /// <returns>True for "unknown:name".</returns>
        public static bool IsUnknown(string reference)
        {
            return reference.StartsWith(UnknownPrefix, StringComparison.Ordinal);
        }

        #endregion

        #region Private-Methods

        private static void ValidateProbe(DatasetCorpus corpus, DatasetProbe probe, Dictionary<string, DatasetCorpus> corpora, HashSet<string> probeIds, List<string> errors)
        {
            string where = corpus.Id + "/" + probe.Id;
            if (!_IdPattern.IsMatch(probe.Id ?? String.Empty)) errors.Add(where + ": probe id must be 1 to 16 lower case letters, digits, and dashes.");
            if (!probeIds.Add(probe.Id ?? String.Empty)) errors.Add(where + ": probe id is used twice.");
            if (String.IsNullOrWhiteSpace(probe.Type)) errors.Add(where + ": Type is required.");
            if (String.IsNullOrWhiteSpace(probe.Category)) errors.Add(where + ": Category is required.");
            if (probe.Devices.Count < 1) errors.Add(where + ": Devices is empty.");
            if (!_EventTypes.Contains(probe.Data.EventType)) errors.Add(where + ": Data.EventType must be Motion, Offline, Online, or Test.");
            if (probe.Data.CameraId != null && !_CameraPattern.IsMatch(probe.Data.CameraId)) errors.Add(where + ": Data.CameraId must be letters, digits, '_' or '-', at most 64.");

            TamperEnum tamper;
            if (!Enum.TryParse<TamperEnum>(probe.Tamper, false, out tamper)) errors.Add(where + ": Tamper '" + probe.Tamper + "' is not known.");

            HashSet<string> distinct = new HashSet<string>(StringComparer.Ordinal);
            foreach (string reference in probe.Devices)
            {
                distinct.Add(reference);
                if (!Resolves(corpus, reference, corpora)) errors.Add(where + ": device reference '" + reference + "' does not resolve.");
            }

            foreach (string reference in probe.Expect.Delivered)
            {
                if (!distinct.Contains(reference)) errors.Add(where + ": Expect.Delivered names '" + reference + "', which the probe does not send to.");
                if (IsUnknown(reference) || IsForeign(reference)) errors.Add(where + ": Expect.Delivered names '" + reference + "', which this server cannot reach.");
            }

            if (probe.Expect.Delivered.Distinct(StringComparer.Ordinal).Count() != probe.Expect.Delivered.Count) errors.Add(where + ": Expect.Delivered repeats a device.");

            bool valid = probe.Title.Length >= 1 && probe.Title.Length <= 64 && (probe.Body == null || probe.Body.Length <= 178)
                && probe.TimeToLiveSeconds >= 0 && probe.TimeToLiveSeconds <= 3600 && distinct.Count <= 50;
            bool signed = tamper == TamperEnum.None || tamper == TamperEnum.ReusedNonce;

            if (probe.Expect.Status == 200)
            {
                if (tamper != TamperEnum.None) errors.Add(where + ": a spoiled request cannot expect 200.");
                if (!valid) errors.Add(where + ": the request breaks a documented limit, so it cannot expect 200.");
                foreach (string reference in distinct)
                {
                    if (!probe.Expect.Outcomes.ContainsKey(reference)) errors.Add(where + ": Expect.Outcomes has no entry for '" + reference + "'.");
                }

                foreach (KeyValuePair<string, string> outcome in probe.Expect.Outcomes)
                {
                    if (!distinct.Contains(outcome.Key)) errors.Add(where + ": Expect.Outcomes names '" + outcome.Key + "', which the probe does not send to.");
                    if (!Outcomes.Contains(outcome.Value)) errors.Add(where + ": outcome '" + outcome.Value + "' is not known.");
                    if ((IsUnknown(outcome.Key) || IsForeign(outcome.Key)) && outcome.Value != "NotFound") errors.Add(where + ": '" + outcome.Key + "' cannot be reached, so its outcome must be NotFound.");
                }
            }
            else
            {
                if (probe.Expect.Outcomes.Count > 0) errors.Add(where + ": Expect.Outcomes must be empty when the status is not 200.");
                if (signed && valid && tamper != TamperEnum.ReusedNonce) errors.Add(where + ": a valid, correctly signed request cannot expect " + probe.Expect.Status + ".");
                if (tamper != TamperEnum.ReusedNonce && probe.Expect.Delivered.Count > 0) errors.Add(where + ": a refused request delivers nothing.");
            }

            bool anyAccepted = probe.Expect.Outcomes.Values.Any(v => v == "Accepted");
            if (probe.Negative && anyAccepted) errors.Add(where + ": a negative probe cannot expect an Accepted push.");
            if (!probe.Negative && !anyAccepted) errors.Add(where + ": a probe that accepts nothing must be marked Negative.");

            if (probe.WaitForInactive != null && !corpus.Devices.Any(d => d.Id == probe.WaitForInactive))
                errors.Add(where + ": WaitForInactive names '" + probe.WaitForInactive + "', which is not a device of this corpus.");
        }

        private static bool Resolves(DatasetCorpus corpus, string reference, Dictionary<string, DatasetCorpus> corpora)
        {
            if (IsUnknown(reference)) return _IdPattern.IsMatch(reference.Substring(UnknownPrefix.Length));
            if (IsForeign(reference))
            {
                string[] parts = reference.Split('/');
                DatasetCorpus? other;
                return parts.Length == 2 && parts[0] != corpus.Id && corpora.TryGetValue(parts[0], out other) && other.Devices.Any(d => d.Id == parts[1]);
            }

            return corpus.Devices.Any(d => d.Id == reference);
        }

        #endregion
    }
}

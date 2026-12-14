namespace Test.Relay.Benchmark.Reporting
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// What happened to one probe, with everything needed to re-analyze it offline.
    /// </summary>
    public class ProbeOutcome
    {
        /// <summary>
        /// Corpus.
        /// </summary>
        public string Corpus { get; set; } = String.Empty;

        /// <summary>
        /// Probe.
        /// </summary>
        public string ProbeId { get; set; } = String.Empty;

        /// <summary>
        /// Probe type.
        /// </summary>
        public string Type { get; set; } = String.Empty;

        /// <summary>
        /// Probe category.
        /// </summary>
        public string Category { get; set; } = String.Empty;

        /// <summary>
        /// Whether the correct outcome accepts nothing.
        /// </summary>
        public bool Negative { get; set; } = false;

        /// <summary>
        /// How the request was spoiled.
        /// </summary>
        public string Tamper { get; set; } = "None";

        /// <summary>
        /// Whether every check passed.
        /// </summary>
        public bool Passed { get; set; } = false;

        /// <summary>
        /// 1 when passed, else 0. Errors score 0 and stay in the mean.
        /// </summary>
        public double Score { get; set; } = 0;

        /// <summary>
        /// Status the oracle expects.
        /// </summary>
        public int ExpectedStatus { get; set; } = 0;

        /// <summary>
        /// Status the relay answered, or 0 when it did not answer.
        /// </summary>
        public int Status { get; set; } = 0;

        /// <summary>
        /// Status of the original request of a replay.
        /// </summary>
        public int? PriorStatus { get; set; } = null;

        /// <summary>
        /// Outcome per device reference the oracle expects.
        /// </summary>
        public Dictionary<string, string> ExpectedOutcomes { get; set; } = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>
        /// Outcome per device reference the relay answered.
        /// </summary>
        public Dictionary<string, string> Outcomes { get; set; } = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>
        /// Device references that should reach the provider.
        /// </summary>
        public List<string> ExpectedDelivered { get; set; } = new List<string>();

        /// <summary>
        /// Device references whose token reached the provider, once per message.
        /// </summary>
        public List<string> Delivered { get; set; } = new List<string>();

        /// <summary>
        /// Messages expected at the provider.
        /// </summary>
        public int ExpectedDeliveries { get; set; } = 0;

        /// <summary>
        /// Expected messages that arrived once, to the right token, with the exact payload.
        /// </summary>
        public int CorrectDeliveries { get; set; } = 0;

        /// <summary>
        /// Messages to a token the oracle did not expect.
        /// </summary>
        public int Misroutes { get; set; } = 0;

        /// <summary>
        /// Extra copies of an expected message.
        /// </summary>
        public int Duplicates { get; set; } = 0;

        /// <summary>
        /// Messages to the right token with a wrong field.
        /// </summary>
        public int PayloadMismatches { get; set; } = 0;

        /// <summary>
        /// Client-side time of the judged request.
        /// </summary>
        public double LatencyMs { get; set; } = 0;

        /// <summary>
        /// Event ID the harness gave this probe in this run.
        /// </summary>
        public string EventId { get; set; } = String.Empty;

        /// <summary>
        /// Every check that failed.
        /// </summary>
        public List<string> Failures { get; set; } = new List<string>();
    }
}

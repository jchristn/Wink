namespace Test.Relay.Benchmark.Reporting
{
    using Test.Relay.Benchmark.Metrics;

    /// <summary>
    /// Headline numbers of a delivery run.
    /// </summary>
    public class DeliverySummary
    {
        /// <summary>
        /// Probes run.
        /// </summary>
        public int Probes { get; set; } = 0;

        /// <summary>
        /// Probes that passed.
        /// </summary>
        public int Passed { get; set; } = 0;

        /// <summary>
        /// Pass rate with a 95% bootstrap interval.
        /// </summary>
        public ConfidenceInterval PassRate { get; set; } = new ConfidenceInterval();

        /// <summary>
        /// Probes that expect at least one accepted push.
        /// </summary>
        public int PositiveProbes { get; set; } = 0;

        /// <summary>
        /// Positive probes that passed.
        /// </summary>
        public int PositivePassed { get; set; } = 0;

        /// <summary>
        /// Probes whose correct outcome accepts nothing.
        /// </summary>
        public int NegativeProbes { get; set; } = 0;

        /// <summary>
        /// Negative probes that passed.
        /// </summary>
        public int NegativePassed { get; set; } = 0;

        /// <summary>
        /// Messages expected at the provider.
        /// </summary>
        public int ExpectedDeliveries { get; set; } = 0;

        /// <summary>
        /// Messages that arrived once, to the right token, with the exact payload.
        /// </summary>
        public int CorrectDeliveries { get; set; } = 0;

        /// <summary>
        /// Messages to a token that should have got nothing.
        /// </summary>
        public int Misroutes { get; set; } = 0;

        /// <summary>
        /// Extra copies.
        /// </summary>
        public int Duplicates { get; set; } = 0;

        /// <summary>
        /// Messages with a wrong field.
        /// </summary>
        public int PayloadMismatches { get; set; } = 0;

        /// <summary>
        /// Expected messages that reached the right token, over expected messages.
        /// </summary>
        public double CorrectRouteRate { get; set; } = 0;

        /// <summary>
        /// Correct deliveries over messages that reached the right token.
        /// </summary>
        public double PayloadIntegrityRate { get; set; } = 0;

        /// <summary>
        /// Negative probes passed over negative probes.
        /// </summary>
        public double NegativeRejectionRate { get; set; } = 0;

        /// <summary>
        /// Probes with no answer from the relay.
        /// </summary>
        public int TransportErrors { get; set; } = 0;

        /// <summary>
        /// Client-side latency of every judged request. Informational: the gate does not use it.
        /// </summary>
        public LatencyStats Latency { get; set; } = new LatencyStats();
    }
}

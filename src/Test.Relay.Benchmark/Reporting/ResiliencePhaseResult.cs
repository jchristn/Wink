namespace Test.Relay.Benchmark.Reporting
{
    using System;
    using System.Collections.Generic;
    using Test.Relay.Benchmark.Metrics;

    /// <summary>
    /// One phase of a resilience scenario.
    /// </summary>
    public class ResiliencePhaseResult
    {
        /// <summary>
        /// before, fault, or recovery.
        /// </summary>
        public string Phase { get; set; } = String.Empty;

        /// <summary>
        /// Length of the phase.
        /// </summary>
        public double Seconds { get; set; } = 0;

        /// <summary>
        /// Requests sent.
        /// </summary>
        public int Sent { get; set; } = 0;

        /// <summary>
        /// Answers by HTTP status (0 for no answer).
        /// </summary>
        public Dictionary<string, int> Statuses { get; set; } = new Dictionary<string, int>(StringComparer.Ordinal);

        /// <summary>
        /// Device outcomes of 200 answers.
        /// </summary>
        public Dictionary<string, int> Outcomes { get; set; } = new Dictionary<string, int>(StringComparer.Ordinal);

        /// <summary>
        /// Latency of every answered request, measured from its scheduled send time.
        /// </summary>
        public LatencyStats Latency { get; set; } = new LatencyStats();
    }
}

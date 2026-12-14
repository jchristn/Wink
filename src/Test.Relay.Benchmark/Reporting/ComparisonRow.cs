namespace Test.Relay.Benchmark.Reporting
{
    using System;

    /// <summary>
    /// One compared metric.
    /// </summary>
    public class ComparisonRow
    {
        /// <summary>
        /// Metric and group.
        /// </summary>
        public string Metric { get; set; } = String.Empty;

        /// <summary>
        /// Baseline value.
        /// </summary>
        public string Baseline { get; set; } = String.Empty;

        /// <summary>
        /// Candidate value.
        /// </summary>
        public string Candidate { get; set; } = String.Empty;

        /// <summary>
        /// Candidate minus baseline.
        /// </summary>
        public string Delta { get; set; } = String.Empty;

        /// <summary>
        /// 95% bootstrap interval of the difference, when computed.
        /// </summary>
        public string Interval { get; set; } = String.Empty;

        /// <summary>
        /// Whether this row is a regression.
        /// </summary>
        public bool Regressed { get; set; } = false;

        /// <summary>
        /// Why it is or is not a regression.
        /// </summary>
        public string Note { get; set; } = String.Empty;
    }
}

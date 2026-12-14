namespace Test.Relay.Benchmark.Reporting
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Result of the compare command.
    /// </summary>
    public class ComparisonResult
    {
        /// <summary>
        /// Report kind.
        /// </summary>
        public string Kind { get; set; } = String.Empty;

        /// <summary>
        /// Baseline report.
        /// </summary>
        public string BaselineFile { get; set; } = String.Empty;

        /// <summary>
        /// Candidate report.
        /// </summary>
        public string CandidateFile { get; set; } = String.Empty;

        /// <summary>
        /// Options.
        /// </summary>
        public SortedDictionary<string, string> Options { get; set; } = new SortedDictionary<string, string>(StringComparer.Ordinal);

        /// <summary>
        /// Compared metrics.
        /// </summary>
        public List<ComparisonRow> Rows { get; set; } = new List<ComparisonRow>();

        /// <summary>
        /// Items in the baseline only.
        /// </summary>
        public List<string> MissingInCandidate { get; set; } = new List<string>();

        /// <summary>
        /// Items in the candidate only.
        /// </summary>
        public List<string> MissingInBaseline { get; set; } = new List<string>();

        /// <summary>
        /// Every regression found.
        /// </summary>
        public List<string> Regressions { get; set; } = new List<string>();

        /// <summary>
        /// Whether the candidate regressed.
        /// </summary>
        public bool Regression { get; set; } = false;
    }
}

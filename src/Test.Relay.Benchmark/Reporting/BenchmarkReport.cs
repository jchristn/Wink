namespace Test.Relay.Benchmark.Reporting
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// A report: provenance, options, and the result of one command. Written as JSON and Markdown with the same base name.
    /// </summary>
    public class BenchmarkReport
    {
        /// <summary>
        /// delivery, load, or resilience.
        /// </summary>
        public string Kind { get; set; } = String.Empty;

        /// <summary>
        /// Dataset or workload name, used in the file name.
        /// </summary>
        public string Dataset { get; set; } = String.Empty;

        /// <summary>
        /// Run label.
        /// </summary>
        public string? Label { get; set; } = null;

        /// <summary>
        /// Report format version.
        /// </summary>
        public string HarnessFormat { get; set; } = "1";

        /// <summary>
        /// Start.
        /// </summary>
        public DateTime StartedUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// End.
        /// </summary>
        public DateTime FinishedUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// True when some input could not be set up. Such a report is not comparable.
        /// </summary>
        public bool Incomplete { get; set; } = false;

        /// <summary>
        /// What could not be set up.
        /// </summary>
        public List<string> IncompleteReasons { get; set; } = new List<string>();

        /// <summary>
        /// What produced the report.
        /// </summary>
        public Provenance Provenance { get; set; } = new Provenance();

        /// <summary>
        /// Every option, defaults included.
        /// </summary>
        public SortedDictionary<string, string> Options { get; set; } = new SortedDictionary<string, string>(StringComparer.Ordinal);

        /// <summary>
        /// Pooled client settings.
        /// </summary>
        public HttpClientSettings Http { get; set; } = new HttpClientSettings();

        /// <summary>
        /// Notes about this run.
        /// </summary>
        public List<string> Notes { get; set; } = new List<string>();

        /// <summary>
        /// Delivery result.
        /// </summary>
        public DeliveryResult? Delivery { get; set; } = null;

        /// <summary>
        /// Load result.
        /// </summary>
        public LoadResult? Load { get; set; } = null;

        /// <summary>
        /// Resilience result.
        /// </summary>
        public ResilienceResult? Resilience { get; set; } = null;
    }
}

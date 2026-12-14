namespace Test.Relay.Benchmark.Runners
{
    using System;
    using System.Collections.Generic;
    using Test.Relay.Benchmark.Reporting;

    /// <summary>
    /// One round of the history: a name and the report chosen for each kind and dataset.
    /// </summary>
    public class HistoryRound
    {
        /// <summary>
        /// Round name, such as R1.
        /// </summary>
        public string Name { get; set; } = String.Empty;

        /// <summary>
        /// Selector: a run label or a UTC timestamp prefix.
        /// </summary>
        public string Selector { get; set; } = String.Empty;

        /// <summary>
        /// Report per "kind dataset", with its file name.
        /// </summary>
        public Dictionary<string, BenchmarkReport> Reports { get; set; } = new Dictionary<string, BenchmarkReport>(StringComparer.Ordinal);

        /// <summary>
        /// File name per "kind dataset".
        /// </summary>
        public Dictionary<string, string> Files { get; set; } = new Dictionary<string, string>(StringComparer.Ordinal);
    }
}

namespace Test.Relay.Benchmark.Metrics
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// One line of the Prometheus text format.
    /// </summary>
    public class PrometheusSample
    {
        /// <summary>
        /// Metric name.
        /// </summary>
        public string Name { get; set; } = String.Empty;

        /// <summary>
        /// Labels.
        /// </summary>
        public Dictionary<string, string> Labels { get; set; } = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>
        /// Value.
        /// </summary>
        public double Value { get; set; } = 0;
    }
}

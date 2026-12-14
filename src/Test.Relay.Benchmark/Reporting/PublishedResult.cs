namespace Test.Relay.Benchmark.Reporting
{
    using System;

    /// <summary>
    /// A published result for the same metric on the same data.
    /// </summary>
    public class PublishedResult
    {
        /// <summary>
        /// System or method.
        /// </summary>
        public string Name { get; set; } = String.Empty;

        /// <summary>
        /// Metric.
        /// </summary>
        public string Metric { get; set; } = String.Empty;

        /// <summary>
        /// Value.
        /// </summary>
        public double Value { get; set; } = 0;

        /// <summary>
        /// Where it was published.
        /// </summary>
        public string Source { get; set; } = String.Empty;
    }
}

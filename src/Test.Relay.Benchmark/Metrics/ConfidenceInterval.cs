namespace Test.Relay.Benchmark.Metrics
{
    /// <summary>
    /// A point estimate with a 95% percentile bootstrap interval.
    /// </summary>
    public class ConfidenceInterval
    {
        /// <summary>
        /// Point estimate.
        /// </summary>
        public double Value { get; set; } = 0;

        /// <summary>
        /// Lower bound (2.5th percentile of the resamples).
        /// </summary>
        public double Lower { get; set; } = 0;

        /// <summary>
        /// Upper bound (97.5th percentile of the resamples).
        /// </summary>
        public double Upper { get; set; } = 0;

        /// <summary>
        /// Resamples drawn.
        /// </summary>
        public int Resamples { get; set; } = 0;

        /// <summary>
        /// Seed of the resampling.
        /// </summary>
        public int Seed { get; set; } = 0;
    }
}

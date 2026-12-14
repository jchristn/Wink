namespace Test.Relay.Benchmark.Runners
{
    /// <summary>
    /// Thresholds of the compare command.
    /// </summary>
    public class CompareOptions
    {
        /// <summary>
        /// Largest drop of a quality metric that is not a regression.
        /// </summary>
        public double Tolerance { get; set; } = 0.01;

        /// <summary>
        /// One minus the confidence level of the bootstrap intervals.
        /// </summary>
        public double Alpha { get; set; } = 0.05;

        /// <summary>
        /// Largest relative growth of p95 latency or recovery time that is not a regression.
        /// </summary>
        public double LatencyTolerance { get; set; } = 0.2;

        /// <summary>
        /// Compare the common items when the item sets differ.
        /// </summary>
        public bool AllowPartial { get; set; } = false;

        /// <summary>
        /// Treat any probe that went from pass to fail as a regression (delivery reports).
        /// </summary>
        public bool Strict { get; set; } = true;

        /// <summary>
        /// Bootstrap resamples.
        /// </summary>
        public int Resamples { get; set; } = 2000;

        /// <summary>
        /// Bootstrap seed.
        /// </summary>
        public int Seed { get; set; } = 20261214;
    }
}

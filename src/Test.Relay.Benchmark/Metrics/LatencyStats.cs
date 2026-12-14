namespace Test.Relay.Benchmark.Metrics
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// Latency percentiles in milliseconds. Percentiles are nearest-rank: the value at rank ceil(p * n) of the sorted samples.
    /// </summary>
    public class LatencyStats
    {
        #region Public-Members

        /// <summary>
        /// Samples.
        /// </summary>
        public int Count { get; set; } = 0;

        /// <summary>
        /// Mean.
        /// </summary>
        public double Mean { get; set; } = 0;

        /// <summary>
        /// Median.
        /// </summary>
        public double P50 { get; set; } = 0;

        /// <summary>
        /// 90th percentile.
        /// </summary>
        public double P90 { get; set; } = 0;

        /// <summary>
        /// 95th percentile.
        /// </summary>
        public double P95 { get; set; } = 0;

        /// <summary>
        /// 99th percentile.
        /// </summary>
        public double P99 { get; set; } = 0;

        /// <summary>
        /// Largest sample.
        /// </summary>
        public double Max { get; set; } = 0;

        #endregion

        #region Public-Methods

        /// <summary>
        /// Summarize samples.
        /// </summary>
        /// <param name="samples">Samples in milliseconds.</param>
        /// <returns>Summary; all zero when there are no samples.</returns>
        public static LatencyStats From(IEnumerable<double> samples)
        {
            double[] sorted = samples.OrderBy(s => s).ToArray();
            LatencyStats stats = new LatencyStats { Count = sorted.Length };
            if (sorted.Length < 1) return stats;
            stats.Mean = Round(sorted.Average());
            stats.P50 = Round(Percentile(sorted, 0.50));
            stats.P90 = Round(Percentile(sorted, 0.90));
            stats.P95 = Round(Percentile(sorted, 0.95));
            stats.P99 = Round(Percentile(sorted, 0.99));
            stats.Max = Round(sorted[sorted.Length - 1]);
            return stats;
        }

        /// <summary>
        /// Nearest-rank percentile of sorted samples.
        /// </summary>
        /// <param name="sorted">Samples in ascending order.</param>
        /// <param name="p">Fraction from 0 to 1.</param>
        /// <returns>Percentile, or 0 for no samples.</returns>
        public static double Percentile(double[] sorted, double p)
        {
            if (sorted.Length < 1) return 0;
            int rank = (int)Math.Ceiling(p * sorted.Length);
            return sorted[Math.Clamp(rank, 1, sorted.Length) - 1];
        }

        /// <summary>
        /// Round to three decimals.
        /// </summary>
        /// <param name="value">Value.</param>
        /// <returns>Rounded value.</returns>
        public static double Round(double value)
        {
            return Math.Round(value, 3, MidpointRounding.AwayFromZero);
        }

        #endregion
    }
}

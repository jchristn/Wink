namespace Test.Relay.Benchmark.Metrics
{
    using System;
    using System.Linq;

    /// <summary>
    /// Percentile bootstrap with a fixed seed, so the same inputs always give the same interval.
    /// </summary>
    public static class Bootstrap
    {
        #region Public-Members

        /// <summary>
        /// Default resamples.
        /// </summary>
        public const int DefaultResamples = 2000;

        /// <summary>
        /// Default seed.
        /// </summary>
        public const int DefaultSeed = 20261214;

        #endregion

        #region Public-Methods

        /// <summary>
        /// Percentile bootstrap interval of the mean (95% by default).
        /// </summary>
        /// <param name="values">Values.</param>
        /// <param name="resamples">Resamples.</param>
        /// <param name="seed">Seed.</param>
        /// <param name="alpha">One minus the confidence level; 0.05 for a 95% interval.</param>
        /// <returns>Interval; all zero for no values.</returns>
        public static ConfidenceInterval Mean(double[] values, int resamples, int seed, double alpha = 0.05)
        {
            ConfidenceInterval interval = new ConfidenceInterval { Resamples = resamples, Seed = seed };
            if (values.Length < 1) return interval;
            interval.Value = LatencyStats.Round(values.Average());
            Random random = new Random(seed);
            double[] means = new double[resamples];
            for (int r = 0; r < resamples; r++)
            {
                double sum = 0;
                for (int i = 0; i < values.Length; i++) sum += values[random.Next(values.Length)];
                means[r] = sum / values.Length;
            }

            Array.Sort(means);
            interval.Lower = LatencyStats.Round(LatencyStats.Percentile(means, alpha / 2));
            interval.Upper = LatencyStats.Round(LatencyStats.Percentile(means, 1 - alpha / 2));
            return interval;
        }

        /// <summary>
        /// 95% interval of the mean paired difference, candidate minus baseline.
        /// </summary>
        /// <param name="baseline">Baseline values.</param>
        /// <param name="candidate">Candidate values, in the same order.</param>
        /// <param name="resamples">Resamples.</param>
        /// <param name="seed">Seed.</param>
        /// <param name="alpha">One minus the confidence level.</param>
        /// <returns>Interval.</returns>
        /// <exception cref="ArgumentException">Thrown when the arrays differ in length.</exception>
        public static ConfidenceInterval PairedDifference(double[] baseline, double[] candidate, int resamples, int seed, double alpha = 0.05)
        {
            if (baseline.Length != candidate.Length) throw new ArgumentException("Paired arrays must have the same length.", nameof(candidate));
            double[] differences = new double[baseline.Length];
            for (int i = 0; i < baseline.Length; i++) differences[i] = candidate[i] - baseline[i];
            return Mean(differences, resamples, seed, alpha);
        }

        /// <summary>
        /// 95% interval of the difference of a percentile between two independent samples, candidate minus baseline.
        /// </summary>
        /// <param name="baseline">Baseline samples.</param>
        /// <param name="candidate">Candidate samples.</param>
        /// <param name="p">Percentile as a fraction.</param>
        /// <param name="resamples">Resamples.</param>
        /// <param name="seed">Seed.</param>
        /// <param name="alpha">One minus the confidence level.</param>
        /// <returns>Interval; all zero when either sample is empty.</returns>
        public static ConfidenceInterval PercentileDifference(double[] baseline, double[] candidate, double p, int resamples, int seed, double alpha = 0.05)
        {
            ConfidenceInterval interval = new ConfidenceInterval { Resamples = resamples, Seed = seed };
            if (baseline.Length < 1 || candidate.Length < 1) return interval;
            double[] a = baseline.OrderBy(v => v).ToArray();
            double[] b = candidate.OrderBy(v => v).ToArray();
            interval.Value = LatencyStats.Round(LatencyStats.Percentile(b, p) - LatencyStats.Percentile(a, p));
            Random random = new Random(seed);
            double[] differences = new double[resamples];
            double[] ra = new double[a.Length];
            double[] rb = new double[b.Length];
            for (int r = 0; r < resamples; r++)
            {
                for (int i = 0; i < a.Length; i++) ra[i] = a[random.Next(a.Length)];
                for (int i = 0; i < b.Length; i++) rb[i] = b[random.Next(b.Length)];
                Array.Sort(ra);
                Array.Sort(rb);
                differences[r] = LatencyStats.Percentile(rb, p) - LatencyStats.Percentile(ra, p);
            }

            Array.Sort(differences);
            interval.Lower = LatencyStats.Round(LatencyStats.Percentile(differences, alpha / 2));
            interval.Upper = LatencyStats.Round(LatencyStats.Percentile(differences, 1 - alpha / 2));
            return interval;
        }

        #endregion
    }
}

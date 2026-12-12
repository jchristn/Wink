namespace Wink.Core.Helpers
{
    using System;

    /// <summary>
    /// Splits a time range into equal buckets for charts.
    /// </summary>
    public class TimeSeriesRange
    {
        #region Public-Members

        /// <summary>
        /// Most buckets one range may have.
        /// </summary>
        public const int MaxBuckets = 1000;

        /// <summary>
        /// Start, aligned down to a bucket boundary.
        /// </summary>
        public DateTime FromUtc { get; }

        /// <summary>
        /// End.
        /// </summary>
        public DateTime ToUtc { get; }

        /// <summary>
        /// Bucket width in minutes.
        /// </summary>
        public int BucketMinutes { get; }

        /// <summary>
        /// Number of buckets.
        /// </summary>
        public int BucketCount { get; }

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="fromUtc">Start, or null for 24 hours before the end.</param>
        /// <param name="toUtc">End, or null for now.</param>
        /// <param name="bucketMinutes">Bucket width in minutes, clamped to 1 through 10080.</param>
        /// <exception cref="ArgumentException">Thrown when the range is empty or needs more than MaxBuckets buckets.</exception>
        public TimeSeriesRange(DateTime? fromUtc, DateTime? toUtc, int bucketMinutes)
        {
            BucketMinutes = Math.Clamp(bucketMinutes, 1, 10080);
            ToUtc = (toUtc ?? DateTime.UtcNow).ToUniversalTime();
            DateTime from = (fromUtc ?? ToUtc.AddHours(-24)).ToUniversalTime();
            if (from >= ToUtc) throw new ArgumentException("FromUtc must be before ToUtc.");

            long width = TimeSpan.FromMinutes(BucketMinutes).Ticks;
            FromUtc = new DateTime(from.Ticks - (from.Ticks % width), DateTimeKind.Utc);
            double count = Math.Ceiling((ToUtc - FromUtc).Ticks / (double)width);
            if (count > MaxBuckets) throw new ArgumentException("The range needs more than " + MaxBuckets + " buckets. Use a larger BucketMinutes.");
            BucketCount = (int)count;
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Start of a bucket.
        /// </summary>
        /// <param name="index">Bucket index.</param>
        /// <returns>Start time.</returns>
        public DateTime StartOf(int index)
        {
            return FromUtc.AddMinutes((double)BucketMinutes * index);
        }

        /// <summary>
        /// Bucket that holds a time.
        /// </summary>
        /// <param name="value">Time.</param>
        /// <returns>Bucket index, or -1 when the time is null or outside the range.</returns>
        public int IndexOf(DateTime? value)
        {
            if (value == null || value.Value < FromUtc || value.Value >= ToUtc) return -1;
            int index = (int)((value.Value - FromUtc).Ticks / TimeSpan.FromMinutes(BucketMinutes).Ticks);
            return index < BucketCount ? index : -1;
        }

        #endregion
    }
}

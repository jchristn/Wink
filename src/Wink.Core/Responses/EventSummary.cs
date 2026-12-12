namespace Wink.Core.Responses
{
    using System.Collections.Generic;

    /// <summary>
    /// Camera events counted per time bucket.
    /// </summary>
    public class EventSummary
    {
        /// <summary>
        /// Bucket width in minutes.
        /// </summary>
        public int BucketMinutes { get; set; } = 60;

        /// <summary>
        /// Motion events in the range.
        /// </summary>
        public long TotalMotion { get; set; } = 0;

        /// <summary>
        /// Offline and online events in the range.
        /// </summary>
        public long TotalStatus { get; set; } = 0;

        /// <summary>
        /// Buckets, oldest first. Never more than 1000.
        /// </summary>
        public List<EventSummaryBucket> Buckets { get; set; } = new List<EventSummaryBucket>();
    }
}

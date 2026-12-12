namespace Wink.Core.Responses
{
    using System;

    /// <summary>
    /// Camera events in one time bucket.
    /// </summary>
    public class EventSummaryBucket
    {
        /// <summary>
        /// Start of the bucket.
        /// </summary>
        public DateTime BucketStartUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// End of the bucket.
        /// </summary>
        public DateTime BucketEndUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Motion events.
        /// </summary>
        public long MotionCount { get; set; } = 0;

        /// <summary>
        /// Offline and online events.
        /// </summary>
        public long StatusCount { get; set; } = 0;
    }
}

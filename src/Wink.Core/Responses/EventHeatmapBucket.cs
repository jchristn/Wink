namespace Wink.Core.Responses
{
    using System;

    /// <summary>
    /// One column of a heatmap.
    /// </summary>
    public class EventHeatmapBucket
    {
        /// <summary>
        /// Start of the bucket.
        /// </summary>
        public DateTime BucketStartUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// End of the bucket.
        /// </summary>
        public DateTime BucketEndUtc { get; set; } = DateTime.UtcNow;
    }
}

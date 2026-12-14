namespace Wink.Core.Responses
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Motion per camera and time bucket, for a heatmap.
    /// </summary>
    public class EventHeatmap
    {
        /// <summary>
        /// Start of the first bucket, as the caller asked for it.
        /// </summary>
        public DateTime FromUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// End of the last bucket.
        /// </summary>
        public DateTime ToUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Bucket width in minutes.
        /// </summary>
        public int BucketMinutes { get; set; } = 60;

        /// <summary>
        /// Most seconds of motion in any one cell, 0 when there was no motion. Use it to scale colours.
        /// </summary>
        public double MaxMotionSeconds { get; set; } = 0;

        /// <summary>
        /// Motion events that started in the range, over all cameras.
        /// </summary>
        public long TotalCount { get; set; } = 0;

        /// <summary>
        /// Buckets, oldest first. Never more than 1000.
        /// </summary>
        public List<EventHeatmapBucket> Buckets { get; set; } = new List<EventHeatmapBucket>();

        /// <summary>
        /// One row per camera, ordered by name. Cameras without motion are included.
        /// </summary>
        public List<EventHeatmapRow> Cameras { get; set; } = new List<EventHeatmapRow>();
    }
}

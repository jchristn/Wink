namespace Wink.Core.Responses
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// One camera in a heatmap.
    /// </summary>
    public class EventHeatmapRow
    {
        /// <summary>
        /// Camera identifier.
        /// </summary>
        public string CameraId { get; set; } = String.Empty;

        /// <summary>
        /// Camera name.
        /// </summary>
        public string CameraName { get; set; } = String.Empty;

        /// <summary>
        /// Motion events that started in the range.
        /// </summary>
        public long TotalCount { get; set; } = 0;

        /// <summary>
        /// Seconds of motion in the range.
        /// </summary>
        public double TotalMotionSeconds { get; set; } = 0;

        /// <summary>
        /// One cell per bucket, in the order of the buckets.
        /// </summary>
        public List<EventHeatmapCell> Cells { get; set; } = new List<EventHeatmapCell>();
    }
}

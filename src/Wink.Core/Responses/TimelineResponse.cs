namespace Wink.Core.Responses
{
    using System;
    using System.Collections.Generic;
    using Wink.Core.Models;

    /// <summary>
    /// What exists for a camera in a range of time.
    /// </summary>
    public class TimelineResponse
    {
        #region Public-Members

        /// <summary>
        /// Camera identifier.
        /// </summary>
        public string CameraId { get; set; } = String.Empty;

        /// <summary>
        /// Start of the range.
        /// </summary>
        public DateTime FromUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// End of the range.
        /// </summary>
        public DateTime ToUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Start of the oldest video of this camera, or null when there is none.
        /// </summary>
        public DateTime? OldestUtc { get; set; } = null;

        /// <summary>
        /// End of the newest video of this camera, or null when there is none.
        /// </summary>
        public DateTime? NewestUtc { get; set; } = null;

        /// <summary>
        /// Size of the video in the range.
        /// </summary>
        public long SizeBytes { get; set; } = 0;

        /// <summary>
        /// Stretches with video, oldest first. Short gaps between segments are closed.
        /// </summary>
        public List<TimeSpanRange> Spans { get; set; } = new List<TimeSpanRange>();

        /// <summary>
        /// Motion and connection events in the range, oldest first. At most 1000.
        /// </summary>
        public List<CameraEvent> Events { get; set; } = new List<CameraEvent>();

        #endregion
    }
}

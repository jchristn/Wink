namespace Wink.Core.Requests
{
    using System;

    /// <summary>
    /// Paging and filters for recordings.
    /// </summary>
    public class RecordingQuery : EnumerationQuery
    {
        /// <summary>
        /// Match the camera.
        /// </summary>
        public string? CameraId { get; set; } = null;

        /// <summary>
        /// Match segments with or without motion.
        /// </summary>
        public bool? HasMotion { get; set; } = null;

        /// <summary>
        /// Match segments that were or were not recorded while motion detection ran.
        /// </summary>
        public bool? MotionWatched { get; set; } = null;

        /// <summary>
        /// Segments that end at or after this time.
        /// </summary>
        public DateTime? FromUtc { get; set; } = null;

        /// <summary>
        /// Segments that start before this time.
        /// </summary>
        public DateTime? ToUtc { get; set; } = null;
    }
}

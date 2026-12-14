namespace Wink.Core.Responses
{
    /// <summary>
    /// Numbers for the home page.
    /// </summary>
    public class OverviewResponse
    {
        /// <summary>
        /// Cameras.
        /// </summary>
        public long CamerasTotal { get; set; } = 0;

        /// <summary>
        /// Cameras online.
        /// </summary>
        public long CamerasOnline { get; set; } = 0;

        /// <summary>
        /// Cameras offline.
        /// </summary>
        public long CamerasOffline { get; set; } = 0;

        /// <summary>
        /// Cameras that discovery added and nobody has named yet.
        /// </summary>
        public long CamerasNew { get; set; } = 0;

        /// <summary>
        /// Saved clips.
        /// </summary>
        public long ClipsTotal { get; set; } = 0;

        /// <summary>
        /// Size of all clips.
        /// </summary>
        public long ClipBytes { get; set; } = 0;

        /// <summary>
        /// Motion events in the last 24 hours.
        /// </summary>
        public long EventsLast24Hours { get; set; } = 0;

        /// <summary>
        /// Events nobody has reviewed.
        /// </summary>
        public long EventsUnacknowledged { get; set; } = 0;

        /// <summary>
        /// Recording segments.
        /// </summary>
        public long RecordingsTotal { get; set; } = 0;

        /// <summary>
        /// Size of all recordings.
        /// </summary>
        public long? RecordingBytes { get; set; } = null;

        /// <summary>
        /// Free space on the storage disk, or null when unknown.
        /// </summary>
        public long? FreeBytes { get; set; } = null;

        /// <summary>
        /// Bytes of video that arrive per hour, from the recordings of the last 6 hours of each camera, or null when there are too few to tell.
        /// </summary>
        public long? RecordingBytesPerHour { get; set; } = null;

        /// <summary>
        /// Hours that video is kept.
        /// </summary>
        public int RecordingRetentionHours { get; set; } = 0;

        /// <summary>
        /// Space that keeping video for RecordingRetentionHours takes at the current rate, or null when the rate is not known. Cameras with
        /// StillRetentionHours count all of their video for that many hours and only the video with motion after that.
        /// </summary>
        public long? RecordingBytesNeeded { get; set; } = null;

        /// <summary>
        /// Space that video can use: what it uses now plus the free space, less the space kept free and within the storage limit.
        /// Null when the free space is not known.
        /// </summary>
        public long? RecordingBytesAvailable { get; set; } = null;

        /// <summary>
        /// Hours of video that fit in RecordingBytesAvailable at the current rate, at most RecordingRetentionHours, counting
        /// that cameras with StillRetentionHours delete video without motion sooner. Null when the rate or the free space is
        /// not known.
        /// </summary>
        public double? RecordingHoursAvailable { get; set; } = null;
    }
}

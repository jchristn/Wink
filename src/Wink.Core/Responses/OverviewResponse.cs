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
    }
}

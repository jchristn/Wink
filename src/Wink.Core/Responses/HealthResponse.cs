namespace Wink.Core.Responses
{
    using System;

    /// <summary>
    /// Server health.
    /// </summary>
    public class HealthResponse
    {
        /// <summary>
        /// Healthy, or Degraded when ffmpeg is missing.
        /// </summary>
        public string Status { get; set; } = "Healthy";

        /// <summary>
        /// Server version.
        /// </summary>
        public string Version { get; set; } = String.Empty;

        /// <summary>
        /// Start time.
        /// </summary>
        public DateTime StartedUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Seconds since start.
        /// </summary>
        public long UptimeSeconds { get; set; } = 0;

        /// <summary>
        /// True when ffmpeg was found.
        /// </summary>
        public bool FfmpegAvailable { get; set; } = false;
    }
}

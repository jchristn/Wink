namespace Wink.Relay.Core.Responses
{
    using System;

    /// <summary>
    /// Relay health.
    /// </summary>
    public class HealthResponse
    {
        /// <summary>
        /// "Healthy".
        /// </summary>
        public string Status { get; set; } = "Healthy";

        /// <summary>
        /// Relay version.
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
    }
}

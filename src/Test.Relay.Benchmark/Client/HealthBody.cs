namespace Test.Relay.Benchmark.Client
{
    using System;

    /// <summary>
    /// Answer of GET /v1.0/api/health.
    /// </summary>
    public class HealthBody
    {
        /// <summary>
        /// Healthy when ready.
        /// </summary>
        public string Status { get; set; } = String.Empty;

        /// <summary>
        /// Relay version.
        /// </summary>
        public string Version { get; set; } = String.Empty;

        /// <summary>
        /// When the relay started.
        /// </summary>
        public DateTime StartedUtc { get; set; } = DateTime.MinValue;

        /// <summary>
        /// Seconds since start.
        /// </summary>
        public long UptimeSeconds { get; set; } = 0;
    }
}

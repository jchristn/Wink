namespace Test.Relay.Benchmark.Client
{
    using System;

    /// <summary>
    /// The outcome for one device.
    /// </summary>
    public class NotificationResultBody
    {
        /// <summary>
        /// Device identifier.
        /// </summary>
        public string DeviceId { get; set; } = String.Empty;

        /// <summary>
        /// Accepted, Gone, RateLimited, Failed, or NotFound.
        /// </summary>
        public string Outcome { get; set; } = String.Empty;

        /// <summary>
        /// Provider reason, when not accepted.
        /// </summary>
        public string? Reason { get; set; } = null;

        /// <summary>
        /// Push record identifier.
        /// </summary>
        public string? PushId { get; set; } = null;
    }
}

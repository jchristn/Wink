namespace Test.Relay.Benchmark.Client
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Body of POST /v1.0/notifications.
    /// </summary>
    public class NotificationBody
    {
        /// <summary>
        /// Relay device identifiers.
        /// </summary>
        public List<string> DeviceIds { get; set; } = new List<string>();

        /// <summary>
        /// Alert title.
        /// </summary>
        public string Title { get; set; } = String.Empty;

        /// <summary>
        /// Alert body.
        /// </summary>
        public string? Body { get; set; } = null;

        /// <summary>
        /// IDs and event type.
        /// </summary>
        public NotificationDataBody Data { get; set; } = new NotificationDataBody();

        /// <summary>
        /// Seconds Expo keeps trying.
        /// </summary>
        public int TimeToLiveSeconds { get; set; } = 600;
    }
}

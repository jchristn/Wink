namespace Test.Relay.Benchmark.Client
{
    using System.Collections.Generic;

    /// <summary>
    /// Answer of POST /v1.0/notifications.
    /// </summary>
    public class NotificationResponseBody
    {
        /// <summary>
        /// One result per device, in the order sent.
        /// </summary>
        public List<NotificationResultBody> Results { get; set; } = new List<NotificationResultBody>();

        /// <summary>
        /// Results that were accepted.
        /// </summary>
        public int AcceptedCount { get; set; } = 0;
    }
}

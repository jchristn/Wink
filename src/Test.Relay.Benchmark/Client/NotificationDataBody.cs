namespace Test.Relay.Benchmark.Client
{
    /// <summary>
    /// The IDs and event type carried with an alert.
    /// </summary>
    public class NotificationDataBody
    {
        /// <summary>
        /// Event identifier.
        /// </summary>
        public string? EventId { get; set; } = null;

        /// <summary>
        /// Camera identifier.
        /// </summary>
        public string? CameraId { get; set; } = null;

        /// <summary>
        /// Motion, Offline, Online, or Test.
        /// </summary>
        public string EventType { get; set; } = "Motion";
    }
}

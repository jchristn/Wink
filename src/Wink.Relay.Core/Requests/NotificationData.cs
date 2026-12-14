namespace Wink.Relay.Core.Requests
{
    using Wink.Relay.Core.Enums;

    /// <summary>
    /// What the app needs to open the event when the alert is tapped: identifiers and an event type only.
    /// </summary>
    public class NotificationData
    {
        /// <summary>
        /// Event identifier at the Wink server. Null for a test alert. At most 64 characters of letters, digits, and underscores.
        /// </summary>
        public string? EventId { get; set; } = null;

        /// <summary>
        /// Camera identifier at the Wink server. At most 64 characters of letters, digits, and underscores.
        /// </summary>
        public string? CameraId { get; set; } = null;

        /// <summary>
        /// Kind of event.
        /// </summary>
        public NotificationEventTypeEnum EventType { get; set; } = NotificationEventTypeEnum.Motion;
    }
}

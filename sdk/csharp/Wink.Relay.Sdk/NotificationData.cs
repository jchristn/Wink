namespace Wink.Relay.Sdk
{
    /// <summary>
    /// Data the app gets with an alert, to open the right screen.
    /// </summary>
    public class NotificationData
    {
        /// <summary>
        /// Event identifier: letters, digits, and underscores, at most 64 characters.
        /// </summary>
        public string? EventId { get; set; } = null;

        /// <summary>
        /// Camera identifier: letters, digits, and underscores, at most 64 characters.
        /// </summary>
        public string? CameraId { get; set; } = null;

        /// <summary>
        /// What the alert is about.
        /// </summary>
        public NotificationEventTypeEnum EventType { get; set; } = NotificationEventTypeEnum.Motion;
    }
}

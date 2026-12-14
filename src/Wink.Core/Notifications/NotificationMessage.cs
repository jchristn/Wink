namespace Wink.Core.Notifications
{
    using System;
    using Wink.Core.Enums;

    /// <summary>
    /// What an alert is about. Senders write the title and body from it with <see cref="AlertText"/>.
    /// </summary>
    public class NotificationMessage
    {
        #region Public-Members

        /// <summary>
        /// Event identifier, or null for a test alert.
        /// </summary>
        public string? EventId { get; set; } = null;

        /// <summary>
        /// What the alert is about.
        /// </summary>
        public NotificationEventTypeEnum EventType { get; set; } = NotificationEventTypeEnum.Motion;

        /// <summary>
        /// Camera identifier, or null for a test alert.
        /// </summary>
        public string? CameraId { get; set; } = null;

        /// <summary>
        /// Camera name, or null for a test alert.
        /// </summary>
        public string? CameraName { get; set; } = null;

        /// <summary>
        /// When the event started.
        /// </summary>
        public DateTime StartUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Whether the camera name may be in the alert text (Notifications.IncludeCameraNames).
        /// </summary>
        public bool IncludeCameraNames { get; set; } = true;

        /// <summary>
        /// Address of the event in the dashboard, or null.
        /// </summary>
        public string? DashboardUrl { get; set; } = null;

        /// <summary>
        /// A link to the event's picture that works for Notifications.WebhookLinkMinutes, or null.
        /// </summary>
        public string? SnapshotUrl { get; set; } = null;

        /// <summary>
        /// Seconds to wait for the picture before sending without it (Notifications.SnapshotWaitSeconds).
        /// </summary>
        public int SnapshotWaitSeconds { get; set; } = 5;

        #endregion
    }
}

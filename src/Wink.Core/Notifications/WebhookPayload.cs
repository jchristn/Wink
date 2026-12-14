namespace Wink.Core.Notifications
{
    using System;
    using Wink.Core.Enums;

    /// <summary>
    /// The JSON body of a webhook alert.
    /// </summary>
    public class WebhookPayload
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
        /// Title of the alert in the server's language.
        /// </summary>
        public string Title { get; set; } = String.Empty;

        /// <summary>
        /// Text of the alert in the server's language.
        /// </summary>
        public string Body { get; set; } = String.Empty;

        /// <summary>
        /// Address of the event in the dashboard, or null when Notifications.PublicUrl is not set.
        /// </summary>
        public string? DashboardUrl { get; set; } = null;

        /// <summary>
        /// A link to the event's picture that works without signing in for Notifications.WebhookLinkMinutes, or null.
        /// </summary>
        public string? SnapshotUrl { get; set; } = null;

        #endregion
    }
}

namespace Wink.Core.Notifications
{
    using System;
    using Wink.Core.Enums;

    /// <summary>
    /// A camera event waiting in the alert queue.
    /// </summary>
    public class NotificationRequest
    {
        #region Public-Members

        /// <summary>
        /// Event identifier.
        /// </summary>
        public string EventId { get; set; } = String.Empty;

        /// <summary>
        /// What the alert is about.
        /// </summary>
        public NotificationEventTypeEnum EventType { get; set; } = NotificationEventTypeEnum.Motion;

        /// <summary>
        /// Camera identifier.
        /// </summary>
        public string CameraId { get; set; } = String.Empty;

        /// <summary>
        /// Camera name when the event happened.
        /// </summary>
        public string CameraName { get; set; } = String.Empty;

        /// <summary>
        /// When the event started.
        /// </summary>
        public DateTime StartUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// When it was queued.
        /// </summary>
        public DateTime QueuedUtc { get; set; } = DateTime.UtcNow;

        #endregion
    }
}

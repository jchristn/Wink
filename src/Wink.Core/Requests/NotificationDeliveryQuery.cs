namespace Wink.Core.Requests
{
    using Wink.Core.Enums;

    /// <summary>
    /// Paging and filters for alerts sent. Use CreatedAfterUtc and CreatedBeforeUtc for a time range.
    /// </summary>
    public class NotificationDeliveryQuery : EnumerationQuery
    {
        #region Public-Members

        /// <summary>
        /// Only alerts for this event.
        /// </summary>
        public string? EventId { get; set; } = null;

        /// <summary>
        /// Only alerts for this camera.
        /// </summary>
        public string? CameraId { get; set; } = null;

        /// <summary>
        /// Only alerts to this phone or channel.
        /// </summary>
        public string? TargetId { get; set; } = null;

        /// <summary>
        /// Only alerts with this outcome.
        /// </summary>
        public NotificationOutcomeEnum? Outcome { get; set; } = null;

        /// <summary>
        /// Only alerts about this.
        /// </summary>
        public NotificationEventTypeEnum? EventType { get; set; } = null;

        #endregion
    }
}

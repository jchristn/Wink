namespace Wink.Core.Models
{
    using System;
    using System.Text.Json.Serialization;
    using Wink.Core.Enums;
    using Wink.Core.Helpers;

    /// <summary>
    /// One alert sent, or not sent, to one phone or channel.
    /// </summary>
    public class NotificationDelivery
    {
        #region Public-Members

        /// <summary>
        /// Record identifier, starting with ntf_.
        /// </summary>
        public string Id
        {
            get
            {
                return _Id;
            }
            set
            {
                if (String.IsNullOrWhiteSpace(value)) throw new ArgumentNullException(nameof(Id));
                _Id = value;
            }
        }

        /// <summary>
        /// The event, or null for a test alert.
        /// </summary>
        public string? EventId { get; set; } = null;

        /// <summary>
        /// The camera, or null for a test alert.
        /// </summary>
        public string? CameraId { get; set; } = null;

        /// <summary>
        /// The camera's current name. Not stored.
        /// </summary>
        public string? CameraName { get; set; } = null;

        /// <summary>
        /// What the alert is about.
        /// </summary>
        public NotificationEventTypeEnum EventType { get; set; } = NotificationEventTypeEnum.Motion;

        /// <summary>
        /// A phone or a channel.
        /// </summary>
        public NotificationTargetTypeEnum TargetType { get; set; } = NotificationTargetTypeEnum.Device;

        /// <summary>
        /// The phone or channel.
        /// </summary>
        public string TargetId { get; set; } = String.Empty;

        /// <summary>
        /// The phone's or channel's current name. Not stored.
        /// </summary>
        public string? TargetName { get; set; } = null;

        /// <summary>
        /// What delivered it.
        /// </summary>
        public NotificationSenderTypeEnum Sender { get; set; } = NotificationSenderTypeEnum.Relay;

        /// <summary>
        /// What happened.
        /// </summary>
        public NotificationOutcomeEnum Outcome { get; set; } = NotificationOutcomeEnum.Delivered;

        /// <summary>
        /// HTTP status of the last attempt, when there was one.
        /// </summary>
        public int? StatusCode { get; set; } = null;

        /// <summary>
        /// Why it failed or was skipped, as English technical detail for logs and API users. Apps show Reason instead.
        /// </summary>
        public string? Error { get; set; } = null;

        /// <summary>
        /// Why it failed or was skipped, for apps to show in the person's language. Null when it was delivered.
        /// </summary>
        public NotificationReasonEnum? Reason { get; set; } = null;

        /// <summary>
        /// When the pause or quiet hours end, for the Paused and QuietHours reasons. Null otherwise.
        /// </summary>
        public DateTime? ReasonUntilUtc { get; set; } = null;

        /// <summary>
        /// Attempts made, 0 when skipped.
        /// </summary>
        public int Attempts { get; set; } = 0;

        /// <summary>
        /// Milliseconds spent sending, over every attempt.
        /// </summary>
        public long DurationMs { get; set; } = 0;

        /// <summary>
        /// Creation time.
        /// </summary>
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Time of the last change. Not returned.
        /// </summary>
        [JsonIgnore]
        public DateTime LastUpdateUtc { get; set; } = DateTime.UtcNow;

        #endregion

        #region Private-Members

        private string _Id = IdGenerator.Generate(Constants.NotificationDeliveryPrefix);

        #endregion
    }
}

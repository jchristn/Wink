namespace Wink.Relay.Core.Responses
{
    using System;
    using Wink.Relay.Core.Enums;

    /// <summary>
    /// Result of a notification for one device.
    /// </summary>
    public class NotificationResult
    {
        /// <summary>
        /// Device identifier, as sent.
        /// </summary>
        public string DeviceId { get; set; } = String.Empty;

        /// <summary>
        /// Outcome.
        /// </summary>
        public NotificationOutcomeEnum Outcome { get; set; } = NotificationOutcomeEnum.Accepted;

        /// <summary>
        /// Why the push was not accepted: Expo's error code or the relay's reason. Null when accepted.
        /// </summary>
        public string? Reason { get; set; } = null;

        /// <summary>
        /// Push record identifier, for the publisher's review. Null for NotFound.
        /// </summary>
        public string? PushId { get; set; } = null;
    }
}

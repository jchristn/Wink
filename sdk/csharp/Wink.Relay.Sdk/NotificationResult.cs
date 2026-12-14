namespace Wink.Relay.Sdk
{
    using System;

    /// <summary>
    /// What happened to an alert for one device.
    /// </summary>
    public class NotificationResult
    {
        /// <summary>
        /// Device identifier.
        /// </summary>
        public string DeviceId { get; set; } = String.Empty;

        /// <summary>
        /// Outcome.
        /// </summary>
        public NotificationOutcomeEnum Outcome { get; set; } = NotificationOutcomeEnum.Failed;

        /// <summary>
        /// Why, when the outcome is not Accepted.
        /// </summary>
        public string? Reason { get; set; } = null;

        /// <summary>
        /// Push record identifier, or null when the device was not found.
        /// </summary>
        public string? PushId { get; set; } = null;
    }
}

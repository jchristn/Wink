namespace Wink.Core.Notifications
{
    using System;
    using Wink.Core.Enums;
    using Wink.Core.Models;

    /// <summary>
    /// A phone or channel that an alert goes to, with its secret decrypted for the sender.
    /// </summary>
    public class NotificationTarget
    {
        #region Public-Members

        /// <summary>
        /// Phone or channel.
        /// </summary>
        public NotificationTargetTypeEnum TargetType { get; set; } = NotificationTargetTypeEnum.Device;

        /// <summary>
        /// Identifier of the phone or channel.
        /// </summary>
        public string Id { get; set; } = String.Empty;

        /// <summary>
        /// Name of the phone or channel.
        /// </summary>
        public string Name { get; set; } = String.Empty;

        /// <summary>
        /// Language of the alert text.
        /// </summary>
        public string Locale { get; set; } = AlertText.DefaultLocale;

        /// <summary>
        /// The phone, when the target is a phone.
        /// </summary>
        public NotificationDevice? Device { get; set; } = null;

        /// <summary>
        /// The channel, when the target is a channel.
        /// </summary>
        public NotificationChannel? Channel { get; set; } = null;

        /// <summary>
        /// The phone's push token, decrypted.
        /// </summary>
        public string? PushToken { get; set; } = null;

        /// <summary>
        /// The channel's secret, decrypted: an ntfy access token or a webhook signing secret.
        /// </summary>
        public string? Secret { get; set; } = null;

        /// <summary>
        /// Why the alert is not sent to this target, such as quiet hours, or null to send it.
        /// </summary>
        public string? SkipReason { get; set; } = null;

        /// <summary>
        /// Why the alert is not sent, for apps, when SkipReason is set.
        /// </summary>
        public NotificationReasonEnum? SkipReasonCode { get; set; } = null;

        /// <summary>
        /// When the pause or quiet hours that skip the alert end, or null.
        /// </summary>
        public DateTime? SkipUntilUtc { get; set; } = null;

        #endregion
    }
}

namespace Wink.Core.Enums
{
    /// <summary>
    /// What delivered an alert.
    /// </summary>
    public enum NotificationSenderTypeEnum
    {
        /// <summary>
        /// The Wink relay, to the Wink app on a phone.
        /// </summary>
        Relay,

        /// <summary>
        /// An ntfy server.
        /// </summary>
        Ntfy,

        /// <summary>
        /// A webhook.
        /// </summary>
        Webhook
    }
}

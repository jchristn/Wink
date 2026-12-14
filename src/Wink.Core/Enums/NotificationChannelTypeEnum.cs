namespace Wink.Core.Enums
{
    /// <summary>
    /// A way to get alerts that does not use the relay.
    /// </summary>
    public enum NotificationChannelTypeEnum
    {
        /// <summary>
        /// An ntfy topic, on ntfy.sh or a server of your own.
        /// </summary>
        Ntfy,

        /// <summary>
        /// An HTTP POST to a URL, signed with a shared secret.
        /// </summary>
        Webhook
    }
}

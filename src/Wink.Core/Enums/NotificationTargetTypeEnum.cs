namespace Wink.Core.Enums
{
    /// <summary>
    /// What an alert went to.
    /// </summary>
    public enum NotificationTargetTypeEnum
    {
        /// <summary>
        /// A phone with the Wink app.
        /// </summary>
        Device,

        /// <summary>
        /// An ntfy topic or a webhook.
        /// </summary>
        Channel
    }
}

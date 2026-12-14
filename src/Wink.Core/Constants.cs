namespace Wink.Core
{
    /// <summary>
    /// Values shared by the whole product.
    /// </summary>
    public static class Constants
    {
        /// <summary>
        /// Product name.
        /// </summary>
        public const string ProductName = "Wink";

        /// <summary>
        /// JSON content type.
        /// </summary>
        public const string JsonContentType = "application/json";

        /// <summary>
        /// Identifier prefix of phones that get alerts.
        /// </summary>
        public const string NotificationDevicePrefix = "ntd_";

        /// <summary>
        /// Identifier prefix of alert channels (ntfy and webhooks).
        /// </summary>
        public const string NotificationChannelPrefix = "nch_";

        /// <summary>
        /// Identifier prefix of alert deliveries.
        /// </summary>
        public const string NotificationDeliveryPrefix = "ntf_";
    }
}

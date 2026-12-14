namespace Wink.Relay.Sdk
{
    /// <summary>
    /// What happened to an alert for one device.
    /// </summary>
    public enum NotificationOutcomeEnum
    {
        /// <summary>
        /// Expo took the push. The receipt comes later.
        /// </summary>
        Accepted,

        /// <summary>
        /// The phone's token is no longer valid. Forget the device.
        /// </summary>
        Gone,

        /// <summary>
        /// A limit was reached for this device or at Expo. Try later.
        /// </summary>
        RateLimited,

        /// <summary>
        /// The push could not be sent. Reason says why.
        /// </summary>
        Failed,

        /// <summary>
        /// The server has no such device.
        /// </summary>
        NotFound
    }
}

namespace Wink.Relay.Core.Enums
{
    /// <summary>
    /// What happened to one push, as stored. A push starts Accepted, and its receipt can change it later.
    /// </summary>
    public enum PushOutcomeEnum
    {
        /// <summary>
        /// Expo took the push. The receipt has not been read yet.
        /// </summary>
        Accepted,

        /// <summary>
        /// Expo's receipt says Apple or Google took the push.
        /// </summary>
        Delivered,

        /// <summary>
        /// The push token is no longer valid. The device was set inactive.
        /// </summary>
        Gone,

        /// <summary>
        /// A limit refused the push, at the relay or at Expo.
        /// </summary>
        RateLimited,

        /// <summary>
        /// Expo refused the push or could not be reached.
        /// </summary>
        Failed,

        /// <summary>
        /// Expo no longer had a receipt when the relay asked for it.
        /// </summary>
        Unknown
    }
}

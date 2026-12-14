namespace Wink.Relay.Core.Enums
{
    /// <summary>
    /// Result for one device of a notification request.
    /// </summary>
    public enum NotificationOutcomeEnum
    {
        /// <summary>
        /// Expo took the push. A later receipt can still find that the device is gone.
        /// </summary>
        Accepted,

        /// <summary>
        /// The device's push token is no longer valid. Remove or replace the device.
        /// </summary>
        Gone,

        /// <summary>
        /// Too many pushes to this device, or Expo asked to slow down. Try again later.
        /// </summary>
        RateLimited,

        /// <summary>
        /// Expo refused the push or could not be reached.
        /// </summary>
        Failed,

        /// <summary>
        /// This server has no device with that identifier.
        /// </summary>
        NotFound
    }
}

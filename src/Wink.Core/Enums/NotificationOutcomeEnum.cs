namespace Wink.Core.Enums
{
    /// <summary>
    /// What happened to one alert for one phone or channel.
    /// </summary>
    public enum NotificationOutcomeEnum
    {
        /// <summary>
        /// The receiver accepted it.
        /// </summary>
        Delivered,

        /// <summary>
        /// It was not delivered.
        /// </summary>
        Failed,

        /// <summary>
        /// The phone is no longer registered for alerts.
        /// </summary>
        Gone,

        /// <summary>
        /// The receiver asked Wink to send less often.
        /// </summary>
        RateLimited,

        /// <summary>
        /// Not sent, for example during quiet hours or a pause.
        /// </summary>
        Skipped
    }
}

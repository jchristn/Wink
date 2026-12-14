namespace Wink.Relay.Sdk
{
    /// <summary>
    /// What an alert is about.
    /// </summary>
    public enum NotificationEventTypeEnum
    {
        /// <summary>
        /// Motion on a camera.
        /// </summary>
        Motion,

        /// <summary>
        /// A camera went offline.
        /// </summary>
        Offline,

        /// <summary>
        /// A camera came back online.
        /// </summary>
        Online,

        /// <summary>
        /// A test alert.
        /// </summary>
        Test
    }
}

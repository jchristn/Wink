namespace Wink.Core.Enums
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
        CameraOffline,

        /// <summary>
        /// A camera is back online.
        /// </summary>
        CameraOnline,

        /// <summary>
        /// A test alert from "Send a test alert".
        /// </summary>
        Test
    }
}

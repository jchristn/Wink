namespace Wink.Relay.Core.Enums
{
    /// <summary>
    /// Kind of event an alert is about. The relay passes it to the phone and never reads it.
    /// </summary>
    public enum NotificationEventTypeEnum
    {
        /// <summary>
        /// A camera saw motion.
        /// </summary>
        Motion,

        /// <summary>
        /// A camera stopped answering.
        /// </summary>
        Offline,

        /// <summary>
        /// A camera answers again.
        /// </summary>
        Online,

        /// <summary>
        /// A test alert.
        /// </summary>
        Test
    }
}

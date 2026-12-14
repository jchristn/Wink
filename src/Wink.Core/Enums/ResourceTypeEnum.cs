namespace Wink.Core.Enums
{
    /// <summary>
    /// What an audit record is about.
    /// </summary>
    public enum ResourceTypeEnum
    {
        /// <summary>
        /// Everything.
        /// </summary>
        All,

        /// <summary>
        /// Users.
        /// </summary>
        User,

        /// <summary>
        /// API credentials.
        /// </summary>
        Credential,

        /// <summary>
        /// Sessions.
        /// </summary>
        Session,

        /// <summary>
        /// Cameras.
        /// </summary>
        Camera,

        /// <summary>
        /// Recorded video.
        /// </summary>
        Recording,

        /// <summary>
        /// Saved clips.
        /// </summary>
        Clip,

        /// <summary>
        /// AI endpoints and harnesses.
        /// </summary>
        AiConnection,

        /// <summary>
        /// Settings and the server itself.
        /// </summary>
        System,

        /// <summary>
        /// Phones that get alerts, alert channels, and the relay.
        /// </summary>
        Notification
    }
}

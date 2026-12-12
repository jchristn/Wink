namespace Wink.Core.Enums
{
    /// <summary>
    /// Connection state of a camera.
    /// </summary>
    public enum CameraStatusEnum
    {
        /// <summary>
        /// Not checked yet.
        /// </summary>
        Unknown,

        /// <summary>
        /// Answering.
        /// </summary>
        Online,

        /// <summary>
        /// Not answering.
        /// </summary>
        Offline,

        /// <summary>
        /// On the network, but Wink needs its user name and password to show video.
        /// </summary>
        NeedsSignIn,

        /// <summary>
        /// Turned off in Wink.
        /// </summary>
        Disabled
    }
}

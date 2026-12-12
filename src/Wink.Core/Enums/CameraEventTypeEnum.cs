namespace Wink.Core.Enums
{
    /// <summary>
    /// What happened.
    /// </summary>
    public enum CameraEventTypeEnum
    {
        /// <summary>
        /// Something moved.
        /// </summary>
        Motion,

        /// <summary>
        /// A camera stopped answering.
        /// </summary>
        CameraOffline,

        /// <summary>
        /// A camera answers again.
        /// </summary>
        CameraOnline,

        /// <summary>
        /// A new camera appeared on the network.
        /// </summary>
        CameraDiscovered
    }
}

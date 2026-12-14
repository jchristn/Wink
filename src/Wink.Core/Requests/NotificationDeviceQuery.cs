namespace Wink.Core.Requests
{
    using Wink.Core.Enums;

    /// <summary>
    /// Paging and filters for phones that get alerts.
    /// </summary>
    public class NotificationDeviceQuery : EnumerationQuery
    {
        #region Public-Members

        /// <summary>
        /// Only phones of this user.
        /// </summary>
        public string? UserId { get; set; } = null;

        /// <summary>
        /// Only phones of this kind.
        /// </summary>
        public NotificationPlatformEnum? Platform { get; set; } = null;

        /// <summary>
        /// Only phones that get alerts for this camera: phones with every camera, and phones that chose it.
        /// </summary>
        public string? CameraId { get; set; } = null;

        /// <summary>
        /// Match the active flag.
        /// </summary>
        public bool? Active { get; set; } = null;

        /// <summary>
        /// Match whether the relay knows the phone.
        /// </summary>
        public bool? RelayRegistered { get; set; } = null;

        #endregion
    }
}

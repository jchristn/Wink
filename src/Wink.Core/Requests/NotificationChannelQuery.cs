namespace Wink.Core.Requests
{
    using Wink.Core.Enums;

    /// <summary>
    /// Paging and filters for alert channels.
    /// </summary>
    public class NotificationChannelQuery : EnumerationQuery
    {
        #region Public-Members

        /// <summary>
        /// Only channels of this type.
        /// </summary>
        public NotificationChannelTypeEnum? Type { get; set; } = null;

        /// <summary>
        /// Only channels that get alerts for this camera: channels with every camera, and channels that chose it.
        /// </summary>
        public string? CameraId { get; set; } = null;

        /// <summary>
        /// Match the active flag.
        /// </summary>
        public bool? Active { get; set; } = null;

        #endregion
    }
}

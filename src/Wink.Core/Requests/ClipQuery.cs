namespace Wink.Core.Requests
{
    using Wink.Core.Enums;

    /// <summary>
    /// Paging and filters for clips.
    /// </summary>
    public class ClipQuery : EnumerationQuery
    {
        #region Public-Members

        /// <summary>
        /// Match the camera.
        /// </summary>
        public string? CameraId { get; set; } = null;

        /// <summary>
        /// Match the state.
        /// </summary>
        public ClipStatusEnum? Status { get; set; } = null;

        #endregion
    }
}

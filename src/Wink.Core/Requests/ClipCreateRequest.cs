namespace Wink.Core.Requests
{
    using System;

    /// <summary>
    /// Video to save as a clip.
    /// </summary>
    public class ClipCreateRequest
    {
        #region Public-Members

        /// <summary>
        /// Camera identifier.
        /// </summary>
        public string CameraId { get; set; } = String.Empty;

        /// <summary>
        /// Start of the clip.
        /// </summary>
        public DateTime StartUtc { get; set; } = DateTime.MinValue;

        /// <summary>
        /// End of the clip.
        /// </summary>
        public DateTime EndUtc { get; set; } = DateTime.MinValue;

        /// <summary>
        /// Name. Uses the camera name when empty.
        /// </summary>
        public string? Name { get; set; } = null;

        #endregion
    }
}

namespace Wink.Core.Requests
{
    /// <summary>
    /// Sign-in details to try on a camera before they are saved.
    /// </summary>
    public class CameraPreviewRequest
    {
        #region Public-Members

        /// <summary>
        /// User name on the camera, or null to use the stored one.
        /// </summary>
        public string? Username { get; set; } = null;

        /// <summary>
        /// Password on the camera, or null to use the stored one.
        /// </summary>
        public string? Password { get; set; } = null;

        #endregion
    }
}

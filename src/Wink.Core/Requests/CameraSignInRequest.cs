namespace Wink.Core.Requests
{
    /// <summary>
    /// Name and sign-in details for a camera.
    /// </summary>
    public class CameraSignInRequest
    {
        #region Public-Members

        /// <summary>
        /// New name, or null to keep it.
        /// </summary>
        public string? Name { get; set; } = null;

        /// <summary>
        /// User name on the camera.
        /// </summary>
        public string? Username { get; set; } = null;

        /// <summary>
        /// Password on the camera.
        /// </summary>
        public string? Password { get; set; } = null;

        #endregion
    }
}

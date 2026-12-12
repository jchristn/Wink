namespace Wink.Core.Cameras
{
    using System;
    using Wink.Core.Models;
    using Wink.Core.Security;

    /// <summary>
    /// Stream URLs of a camera with its stored credentials applied.
    /// </summary>
    public static class CameraStreams
    {
        #region Public-Members

        /// <summary>
        /// Encryption purpose for camera passwords.
        /// </summary>
        public const string PasswordPurpose = "camera-password";

        #endregion

        #region Public-Methods

        /// <summary>
        /// Full-quality stream.
        /// </summary>
        /// <param name="camera">Camera.</param>
        /// <param name="protector">Decrypts the camera password.</param>
        /// <returns>URL with credentials. Never log this value.</returns>
        /// <exception cref="InvalidOperationException">Thrown when the camera has no stream URL.</exception>
        public static string Main(Camera camera, SecretProtector protector)
        {
            return Build(camera, protector, camera.MainStreamUrl ?? camera.SubStreamUrl);
        }

        /// <summary>
        /// Low-resolution stream, or the full-quality one when there is no other.
        /// </summary>
        /// <param name="camera">Camera.</param>
        /// <param name="protector">Decrypts the camera password.</param>
        /// <returns>URL with credentials. Never log this value.</returns>
        /// <exception cref="InvalidOperationException">Thrown when the camera has no stream URL.</exception>
        public static string Sub(Camera camera, SecretProtector protector)
        {
            return Build(camera, protector, camera.SubStreamUrl ?? camera.MainStreamUrl);
        }

        #endregion

        #region Private-Methods

        private static string Build(Camera camera, SecretProtector protector, string? url)
        {
            if (String.IsNullOrWhiteSpace(url)) throw new InvalidOperationException("Camera '" + camera.Name + "' has no stream URL.");
            return StreamUrl.WithCredentials(url, camera.Username, protector.Unprotect(PasswordPurpose, camera.PasswordEncrypted));
        }

        #endregion
    }
}

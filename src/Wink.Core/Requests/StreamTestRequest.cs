namespace Wink.Core.Requests
{
    /// <summary>
    /// Asks the server to open a stream.
    /// </summary>
    public class StreamTestRequest
    {
        /// <summary>
        /// Use the stored credentials of this camera when Username and Password are null.
        /// </summary>
        public string? CameraId { get; set; } = null;

        /// <summary>
        /// Stream URL (rtsp, rtsps, http, or https).
        /// </summary>
        public string? Url { get; set; } = null;

        /// <summary>
        /// User name.
        /// </summary>
        public string? Username { get; set; } = null;

        /// <summary>
        /// Password.
        /// </summary>
        public string? Password { get; set; } = null;
    }
}

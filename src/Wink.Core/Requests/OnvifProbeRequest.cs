namespace Wink.Core.Requests
{
    /// <summary>
    /// Asks a camera to describe itself over ONVIF.
    /// </summary>
    public class OnvifProbeRequest
    {
        /// <summary>
        /// Use the stored address and credentials of this camera for any field left null.
        /// </summary>
        public string? CameraId { get; set; } = null;

        /// <summary>
        /// Hostname or IP address.
        /// </summary>
        public string? Hostname { get; set; } = null;

        /// <summary>
        /// ONVIF port. Default 80.
        /// </summary>
        public int? OnvifPort { get; set; } = null;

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

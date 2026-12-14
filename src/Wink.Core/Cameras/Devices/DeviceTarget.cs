namespace Wink.Core.Cameras.Devices
{
    using System;

    /// <summary>
    /// Where a camera is, and how to sign in to it.
    /// </summary>
    public class DeviceTarget
    {
        /// <summary>
        /// Hostname or IP address.
        /// </summary>
        public string Hostname { get; set; } = String.Empty;

        /// <summary>
        /// ONVIF port.
        /// </summary>
        public int Port { get; set; } = 80;

        /// <summary>
        /// Port of the camera's web page and its manufacturer's interface.
        /// </summary>
        public int WebPort { get; set; } = 80;

        /// <summary>
        /// User name, or null.
        /// </summary>
        public string? Username { get; set; } = null;

        /// <summary>
        /// Password, or null.
        /// </summary>
        public string? Password { get; set; } = null;

        /// <summary>
        /// Milliseconds to wait for each answer.
        /// </summary>
        public int TimeoutMs { get; set; } = 5000;

        /// <summary>
        /// Manufacturer as stored, which chooses the interfaces to try first.
        /// </summary>
        public string? Manufacturer { get; set; } = null;
    }
}

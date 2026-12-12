namespace Wink.Core.Responses
{
    using System.Collections.Generic;

    /// <summary>
    /// What a camera reports about itself over ONVIF.
    /// </summary>
    public class OnvifProbeResult
    {
        /// <summary>
        /// Manufacturer.
        /// </summary>
        public string? Manufacturer { get; set; } = null;

        /// <summary>
        /// Model.
        /// </summary>
        public string? Model { get; set; } = null;

        /// <summary>
        /// Firmware version.
        /// </summary>
        public string? FirmwareVersion { get; set; } = null;

        /// <summary>
        /// Serial number.
        /// </summary>
        public string? SerialNumber { get; set; } = null;

        /// <summary>
        /// Streams, largest picture first. Never more than 32.
        /// </summary>
        public List<CameraStreamProfile> Profiles { get; set; } = new List<CameraStreamProfile>();
    }
}

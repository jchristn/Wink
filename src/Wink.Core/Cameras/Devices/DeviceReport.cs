namespace Wink.Core.Cameras.Devices
{
    using System.Collections.Generic;
    using Wink.Core.Responses;

    /// <summary>
    /// What one interface read from a camera.
    /// </summary>
    public class DeviceReport
    {
        /// <summary>
        /// The interface and what it can do.
        /// </summary>
        public CameraInterface Interface { get; set; } = new CameraInterface();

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
        /// Hardware version.
        /// </summary>
        public string? HardwareId { get; set; } = null;

        /// <summary>
        /// Network hardware address.
        /// </summary>
        public string? MacAddress { get; set; } = null;

        /// <summary>
        /// Name that the camera gives itself.
        /// </summary>
        public string? DeviceName { get; set; } = null;

        /// <summary>
        /// Services with versions.
        /// </summary>
        public List<string> Services { get; set; } = new List<string>();

        /// <summary>
        /// Text on the picture, or null when unknown.
        /// </summary>
        public string? Label { get; set; } = null;

        /// <summary>
        /// Clock, or null when unknown.
        /// </summary>
        public DeviceClock? Clock { get; set; } = null;
    }
}

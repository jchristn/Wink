namespace Wink.Core.Responses
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// What a camera says about itself, read now, and what Wink can change on it.
    /// </summary>
    public class CameraDevice
    {
        /// <summary>
        /// Camera.
        /// </summary>
        public string CameraId { get; set; } = String.Empty;

        /// <summary>
        /// Address of the camera's own web page.
        /// </summary>
        public string? WebUrl { get; set; } = null;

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
        /// ONVIF services with their versions, such as "Media 2.6".
        /// </summary>
        public List<string> OnvifServices { get; set; } = new List<string>();

        /// <summary>
        /// Ways Wink tried to talk to the camera.
        /// </summary>
        public List<CameraInterface> Interfaces { get; set; } = new List<CameraInterface>();

        /// <summary>
        /// Text that the camera writes on its picture, such as its name, or null when it cannot be read.
        /// </summary>
        public string? Label { get; set; } = null;

        /// <summary>
        /// Interface that changes the text, or null when none can.
        /// </summary>
        public string? LabelInterface { get; set; } = null;

        /// <summary>
        /// How the camera sets its clock: NTP or Manual.
        /// </summary>
        public string? ClockMode { get; set; } = null;

        /// <summary>
        /// Time zone as the camera writes it.
        /// </summary>
        public string? ClockTimeZone { get; set; } = null;

        /// <summary>
        /// Time on the camera clock, as it writes it on the picture, such as 2026-12-14T09:26:29.
        /// </summary>
        public string? CameraTime { get; set; } = null;

        /// <summary>
        /// Interface that changes the time zone, or null when none can.
        /// </summary>
        public string? ClockInterface { get; set; } = null;

        /// <summary>
        /// Time zone of the household, from settings, such as America/Los_Angeles.
        /// </summary>
        public string? TimeZone { get; set; } = null;

        /// <summary>
        /// Time now in that time zone, in the same form as CameraTime.
        /// </summary>
        public string? LocalTime { get; set; } = null;

        /// <summary>
        /// Whether the camera clock shows the time of the household, within ten minutes. Null when unknown.
        /// </summary>
        public bool? ClockCorrect { get; set; } = null;

        /// <summary>
        /// A problem to show, or null.
        /// </summary>
        public string? Message { get; set; } = null;

        /// <summary>
        /// When it was read.
        /// </summary>
        public DateTime ReadUtc { get; set; } = DateTime.UtcNow;
    }
}

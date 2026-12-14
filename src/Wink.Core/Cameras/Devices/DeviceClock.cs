namespace Wink.Core.Cameras.Devices
{
    using System;

    /// <summary>
    /// A camera clock.
    /// </summary>
    public class DeviceClock
    {
        /// <summary>
        /// NTP or Manual.
        /// </summary>
        public string? Mode { get; set; } = null;

        /// <summary>
        /// Time zone as the camera writes it.
        /// </summary>
        public string? TimeZone { get; set; } = null;

        /// <summary>
        /// Time on the clock, without a zone.
        /// </summary>
        public DateTime? LocalTime { get; set; } = null;

        /// <summary>
        /// Whether the camera applies daylight saving time.
        /// </summary>
        public bool DaylightSavings { get; set; } = false;
    }
}

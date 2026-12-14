namespace Wink.Core.Cameras.Devices
{
    /// <summary>
    /// Ways that cameras write a time zone.
    /// </summary>
    public enum TimeZoneStyleEnum
    {
        /// <summary>
        /// POSIX TZ, such as PST8PDT,M3.2.0,M11.1.0. ONVIF and Axis use it.
        /// </summary>
        Posix,

        /// <summary>
        /// Hikvision, such as PST+8:00:00PDT01:00:00,M3.2.0/02:00:00,M11.1.0/02:00:00.
        /// </summary>
        Hikvision,

        /// <summary>
        /// The standard offset with its usual sign, such as GMT-08:00. Many Dahua-made cameras use it.
        /// </summary>
        Gmt,

        /// <summary>
        /// The offset in effect now, with daylight saving time turned off, such as GMT-07:00 in summer. For cameras that
        /// read only an offset and do not follow daylight saving time; Wink sets them again when the offset changes.
        /// </summary>
        GmtNow,

        /// <summary>
        /// The standard offset with its usual sign, such as UTC-08:00.
        /// </summary>
        Utc
    }
}

namespace Wink.Core.Requests
{
    using System;

    /// <summary>
    /// Set the time zone of the household, and the clocks of every camera to it.
    /// </summary>
    public class CameraClocksRequest
    {
        /// <summary>
        /// IANA name, such as America/Los_Angeles.
        /// </summary>
        public string TimeZone { get; set; } = String.Empty;
    }
}

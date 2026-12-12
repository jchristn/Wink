namespace Wink.Core.Responses
{
    using System;

    /// <summary>
    /// A camera that answered discovery on the local network.
    /// </summary>
    public class DiscoveredCamera
    {
        /// <summary>
        /// Name the camera reports.
        /// </summary>
        public string? Name { get; set; } = null;

        /// <summary>
        /// Hardware model the camera reports.
        /// </summary>
        public string? Hardware { get; set; } = null;

        /// <summary>
        /// Location the camera reports.
        /// </summary>
        public string? Location { get; set; } = null;

        /// <summary>
        /// IP address.
        /// </summary>
        public string Hostname { get; set; } = String.Empty;

        /// <summary>
        /// ONVIF port.
        /// </summary>
        public int OnvifPort { get; set; } = 80;

        /// <summary>
        /// ONVIF device service URL.
        /// </summary>
        public string? ServiceUrl { get; set; } = null;

        /// <summary>
        /// Manufacturer, when the camera announces it.
        /// </summary>
        public string? Manufacturer { get; set; } = null;

        /// <summary>
        /// Permanent identifier the camera announces.
        /// </summary>
        public string? EndpointId { get; set; } = null;

        /// <summary>
        /// True when the camera speaks ONVIF. False for a device that only has an RTSP stream.
        /// </summary>
        public bool HasOnvif { get; set; } = true;
    }
}

namespace Test.Relay.Benchmark.Client
{
    using System.Collections.Generic;

    /// <summary>
    /// Answer of GET /v1.0/devices.
    /// </summary>
    public class DeviceListBody
    {
        /// <summary>
        /// Devices on this page.
        /// </summary>
        public List<DeviceBody> Objects { get; set; } = new List<DeviceBody>();

        /// <summary>
        /// Whether this is the last page.
        /// </summary>
        public bool EndOfResults { get; set; } = true;

        /// <summary>
        /// Token of the next page.
        /// </summary>
        public string? ContinuationToken { get; set; } = null;
    }
}

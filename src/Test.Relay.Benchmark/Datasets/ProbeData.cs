namespace Test.Relay.Benchmark.Datasets
{
    /// <summary>
    /// Data of a probe's alert.
    /// </summary>
    public class ProbeData
    {
        /// <summary>
        /// Motion, Offline, Online, or Test.
        /// </summary>
        public string EventType { get; set; } = "Motion";

        /// <summary>
        /// Camera identifier, or null.
        /// </summary>
        public string? CameraId { get; set; } = null;
    }
}

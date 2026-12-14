namespace Test.Relay.Benchmark.Runners
{
    using System;

    /// <summary>
    /// A provider failure to inject and what the relay should do about it.
    /// </summary>
    public class ResilienceScenario
    {
        /// <summary>
        /// Scenario name.
        /// </summary>
        public string Name { get; set; } = String.Empty;

        /// <summary>
        /// Stub mode during the fault.
        /// </summary>
        public string Mode { get; set; } = "Ok";

        /// <summary>
        /// Stub delay during the fault.
        /// </summary>
        public int DelayMs { get; set; } = 0;

        /// <summary>
        /// Device outcome every fault-phase request should get.
        /// </summary>
        public string Outcome { get; set; } = "Accepted";

        /// <summary>
        /// Plain description of the expected behavior.
        /// </summary>
        public string Expected { get; set; } = String.Empty;

        /// <summary>
        /// Smallest fault-phase median latency that shows the fault was in effect, in milliseconds; 0 for no check.
        /// </summary>
        public int MinimumMedianMs { get; set; } = 0;
    }
}

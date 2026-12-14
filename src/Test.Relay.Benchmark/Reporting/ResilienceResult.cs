namespace Test.Relay.Benchmark.Reporting
{
    using System.Collections.Generic;

    /// <summary>
    /// Result of the resilience command.
    /// </summary>
    public class ResilienceResult
    {
        /// <summary>
        /// Scenarios in the order run.
        /// </summary>
        public List<ResilienceScenarioResult> Scenarios { get; set; } = new List<ResilienceScenarioResult>();
    }
}

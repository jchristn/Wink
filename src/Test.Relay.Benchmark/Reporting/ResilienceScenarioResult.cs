namespace Test.Relay.Benchmark.Reporting
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// One injected provider failure.
    /// </summary>
    public class ResilienceScenarioResult
    {
        /// <summary>
        /// Scenario name.
        /// </summary>
        public string Name { get; set; } = String.Empty;

        /// <summary>
        /// Stub mode during the fault.
        /// </summary>
        public string StubMode { get; set; } = String.Empty;

        /// <summary>
        /// Stub delay during the fault.
        /// </summary>
        public int DelayMs { get; set; } = 0;

        /// <summary>
        /// What the relay should do.
        /// </summary>
        public string Expected { get; set; } = String.Empty;

        /// <summary>
        /// Phases.
        /// </summary>
        public List<ResiliencePhaseResult> Phases { get; set; } = new List<ResiliencePhaseResult>();

        /// <summary>
        /// Device outcome the fault should give.
        /// </summary>
        public string FaultOutcome { get; set; } = String.Empty;

        /// <summary>
        /// Share of fault-phase requests answered 200 with that outcome.
        /// </summary>
        public double FaultOutcomeRate { get; set; } = 0;

        /// <summary>
        /// 5xx answers in any phase.
        /// </summary>
        public int ServerErrors { get; set; } = 0;

        /// <summary>
        /// Non-2xx answers whose body is not JSON.
        /// </summary>
        public int UncleanErrors { get; set; } = 0;

        /// <summary>
        /// Requests the relay made to the provider while it was faulty (sends and receipt checks).
        /// </summary>
        public long ProviderCalls { get; set; } = 0;

        /// <summary>
        /// Seconds from the end of the fault to the first request sent after it that succeeded.
        /// </summary>
        public double? RecoverySeconds { get; set; } = null;

        /// <summary>
        /// Whether the relay's health route answered after the scenario.
        /// </summary>
        public bool HealthyAfter { get; set; } = false;

        /// <summary>
        /// Whether the relay did what was expected.
        /// </summary>
        public bool Passed { get; set; } = false;

        /// <summary>
        /// What did not go as expected.
        /// </summary>
        public List<string> Failures { get; set; } = new List<string>();
    }
}

namespace Test.Relay.Benchmark.Reporting
{
    using System.Collections.Generic;

    /// <summary>
    /// Result of the delivery command.
    /// </summary>
    public class DeliveryResult
    {
        /// <summary>
        /// Headline numbers.
        /// </summary>
        public DeliverySummary Summary { get; set; } = new DeliverySummary();

        /// <summary>
        /// Pass rate per probe type.
        /// </summary>
        public List<GroupSummary> ByType { get; set; } = new List<GroupSummary>();

        /// <summary>
        /// Pass rate per category.
        /// </summary>
        public List<GroupSummary> ByCategory { get; set; } = new List<GroupSummary>();

        /// <summary>
        /// Every probe.
        /// </summary>
        public List<ProbeOutcome> Probes { get; set; } = new List<ProbeOutcome>();
    }
}

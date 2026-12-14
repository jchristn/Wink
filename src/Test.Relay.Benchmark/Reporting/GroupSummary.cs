namespace Test.Relay.Benchmark.Reporting
{
    using System;

    /// <summary>
    /// Pass rate of a group of probes (a type or a category).
    /// </summary>
    public class GroupSummary
    {
        /// <summary>
        /// Type or category.
        /// </summary>
        public string Group { get; set; } = String.Empty;

        /// <summary>
        /// Probes in the group.
        /// </summary>
        public int Probes { get; set; } = 0;

        /// <summary>
        /// Probes that passed.
        /// </summary>
        public int Passed { get; set; } = 0;

        /// <summary>
        /// Passed divided by probes.
        /// </summary>
        public double PassRate { get; set; } = 0;

        /// <summary>
        /// True when the group has fewer than 20 probes.
        /// </summary>
        public bool Indicative { get; set; } = false;
    }
}

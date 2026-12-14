namespace Test.Relay.Benchmark.Reporting
{
    using System.Collections.Generic;

    /// <summary>
    /// Result of the load command.
    /// </summary>
    public class LoadResult
    {
        /// <summary>
        /// Levels in the order run.
        /// </summary>
        public List<LoadLevelResult> Levels { get; set; } = new List<LoadLevelResult>();

        /// <summary>
        /// Hypotheses checked.
        /// </summary>
        public List<HypothesisCheck> Hypotheses { get; set; } = new List<HypothesisCheck>();
    }
}

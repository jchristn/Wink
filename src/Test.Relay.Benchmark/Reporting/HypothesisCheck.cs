namespace Test.Relay.Benchmark.Reporting
{
    using System;

    /// <summary>
    /// A hypothesis from BENCHMARKING.md and what this run says about it.
    /// </summary>
    public class HypothesisCheck
    {
        /// <summary>
        /// The hypothesis.
        /// </summary>
        public string Statement { get; set; } = String.Empty;

        /// <summary>
        /// Supported, Refuted, or Inconclusive.
        /// </summary>
        public string Verdict { get; set; } = "Inconclusive";

        /// <summary>
        /// The numbers behind the verdict.
        /// </summary>
        public string Evidence { get; set; } = String.Empty;

        /// <summary>
        /// What the verdict does not cover.
        /// </summary>
        public string Caveat { get; set; } = String.Empty;
    }
}

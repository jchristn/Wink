namespace Test.Relay.Benchmark.Reporting
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Published baselines for one dataset, or the reason there are none.
    /// </summary>
    public class DatasetBaselines
    {
        /// <summary>
        /// Why there are or are not published results.
        /// </summary>
        public string Note { get; set; } = String.Empty;

        /// <summary>
        /// Published results.
        /// </summary>
        public List<PublishedResult> Published { get; set; } = new List<PublishedResult>();
    }
}

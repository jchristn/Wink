namespace Test.Relay.Benchmark.Datasets
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// The correct outcome of a probe.
    /// </summary>
    public class ProbeExpectation
    {
        /// <summary>
        /// HTTP status of the relay's answer.
        /// </summary>
        public int Status { get; set; } = 200;

        /// <summary>
        /// Outcome per device reference: Accepted, Gone, RateLimited, Failed, or NotFound. Required for every distinct device
        /// of a 200 answer.
        /// </summary>
        public Dictionary<string, string> Outcomes { get; set; } = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>
        /// Device references whose token must reach the provider exactly once, with the exact payload. Every other token
        /// must get nothing.
        /// </summary>
        public List<string> Delivered { get; set; } = new List<string>();
    }
}

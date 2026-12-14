namespace Test.Relay.Benchmark.Client
{
    /// <summary>
    /// Body of POST /stub/mode, and answer of GET /stub/mode.
    /// </summary>
    public class StubModeBody
    {
        /// <summary>
        /// Ok, Slow, Error, Down, or RateLimit.
        /// </summary>
        public string Mode { get; set; } = "Ok";

        /// <summary>
        /// Delay before every answer, in milliseconds. Used in every mode but Down.
        /// </summary>
        public int DelayMs { get; set; } = 0;

        /// <summary>
        /// Retry-After sent with a 429 in RateLimit mode.
        /// </summary>
        public int RetryAfterSeconds { get; set; } = 2;
    }
}

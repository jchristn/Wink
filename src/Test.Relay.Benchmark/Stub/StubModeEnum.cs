namespace Test.Relay.Benchmark.Stub
{
    /// <summary>
    /// How the Expo stub answers the push routes.
    /// </summary>
    public enum StubModeEnum
    {
        /// <summary>
        /// Tickets and receipts as the push token asks for, after the configured delay.
        /// </summary>
        Ok,

        /// <summary>
        /// The same as Ok, after the configured delay. A separate name so reports say what was meant.
        /// </summary>
        Slow,

        /// <summary>
        /// 500 with an Expo error body.
        /// </summary>
        Error,

        /// <summary>
        /// The connection is dropped without an answer, as when the provider is unreachable.
        /// </summary>
        Down,

        /// <summary>
        /// 429 with Retry-After.
        /// </summary>
        RateLimit
    }
}

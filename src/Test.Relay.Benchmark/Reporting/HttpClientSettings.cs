namespace Test.Relay.Benchmark.Reporting
{
    /// <summary>
    /// Settings of the pooled HTTP client, recorded because they can cap a load test.
    /// </summary>
    public class HttpClientSettings
    {
        /// <summary>
        /// Connection limit per server.
        /// </summary>
        public int MaxConnectionsPerServer { get; set; } = 0;

        /// <summary>
        /// Request timeout.
        /// </summary>
        public int TimeoutMs { get; set; } = 0;

        /// <summary>
        /// Pooled connection lifetime.
        /// </summary>
        public int ConnectionLifetimeSeconds { get; set; } = 0;
    }
}

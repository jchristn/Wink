namespace Test.Relay.Benchmark.Client
{
    using System;

    /// <summary>
    /// A registered server's keys, kept in memory for the run only and never written to a report.
    /// </summary>
    public class ServerCredentials
    {
        /// <summary>
        /// Server identifier.
        /// </summary>
        public string ServerId { get; set; } = String.Empty;

        /// <summary>
        /// Access key.
        /// </summary>
        public string AccessKey { get; set; } = String.Empty;

        /// <summary>
        /// Secret key.
        /// </summary>
        public string SecretKey { get; set; } = String.Empty;
    }
}

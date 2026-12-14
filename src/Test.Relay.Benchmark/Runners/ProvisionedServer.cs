namespace Test.Relay.Benchmark.Runners
{
    using System;
    using System.Collections.Generic;
    using Test.Relay.Benchmark.Client;

    /// <summary>
    /// A server the harness registered for a run, and its devices.
    /// </summary>
    public class ProvisionedServer
    {
        /// <summary>
        /// Corpus or workload the server stands for.
        /// </summary>
        public string Name { get; set; } = String.Empty;

        /// <summary>
        /// Keys, in memory only.
        /// </summary>
        public ServerCredentials? Credentials { get; set; } = null;

        /// <summary>
        /// Relay device ID per dataset device ID.
        /// </summary>
        public Dictionary<string, string> DeviceIds { get; set; } = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>
        /// Push token per dataset device ID.
        /// </summary>
        public Dictionary<string, string> Tokens { get; set; } = new Dictionary<string, string>(StringComparer.Ordinal);
    }
}

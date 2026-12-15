namespace Test.Relay.Benchmark.Client
{
    using System;

    /// <summary>
    /// Body of POST /v1.0/servers.
    /// </summary>
    public class RegisterServerBody
    {
        /// <summary>
        /// Server name, for example "Wink 0.2.0".
        /// </summary>
        public string Name { get; set; } = String.Empty;

        /// <summary>
        /// Server version.
        /// </summary>
        public string? Version { get; set; } = null;
    }
}

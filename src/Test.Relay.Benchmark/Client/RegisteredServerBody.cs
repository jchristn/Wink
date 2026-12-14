namespace Test.Relay.Benchmark.Client
{
    using System;

    /// <summary>
    /// Answer of POST /v1.0/servers. The secret key is returned only here.
    /// </summary>
    public class RegisteredServerBody
    {
        /// <summary>
        /// Server identifier.
        /// </summary>
        public string ServerId { get; set; } = String.Empty;

        /// <summary>
        /// Access key, sent as x-access-key.
        /// </summary>
        public string AccessKey { get; set; } = String.Empty;

        /// <summary>
        /// Secret key, used to sign requests and never sent.
        /// </summary>
        public string SecretKey { get; set; } = String.Empty;
    }
}

namespace Wink.Relay.Core.Requests
{
    using System;

    /// <summary>
    /// Body of POST /v1.0/servers.
    /// </summary>
    public class ServerRegisterRequest
    {
        /// <summary>
        /// Name for the publisher to read, for example "Wink 0.2.0". Required, 1 to 128 characters.
        /// </summary>
        public string Name { get; set; } = String.Empty;

        /// <summary>
        /// Version of the Wink server. Optional, at most 64 characters.
        /// </summary>
        public string? Version { get; set; } = null;
    }
}

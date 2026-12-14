namespace Wink.Relay.Sdk
{
    using System;

    /// <summary>
    /// Body of POST /v1.0/servers.
    /// </summary>
    public class RegisterServerRequest
    {
        /// <summary>
        /// Name for the publisher to read, 1 to 128 characters.
        /// </summary>
        public string Name { get; set; } = String.Empty;

        /// <summary>
        /// Wink version, at most 64 characters, or null.
        /// </summary>
        public string? Version { get; set; } = null;
    }
}

namespace Wink.Relay.Sdk
{
    using System;

    /// <summary>
    /// Answer to GET /v1.0/servers/self.
    /// </summary>
    public class ServerSelf
    {
        /// <summary>
        /// Server identifier.
        /// </summary>
        public string Id { get; set; } = String.Empty;

        /// <summary>
        /// Access key.
        /// </summary>
        public string AccessKey { get; set; } = String.Empty;

        /// <summary>
        /// Name.
        /// </summary>
        public string Name { get; set; } = String.Empty;

        /// <summary>
        /// Wink version, or null.
        /// </summary>
        public string? Version { get; set; } = null;

        /// <summary>
        /// Last four characters of the current secret key.
        /// </summary>
        public string? SecretLastFour { get; set; } = null;

        /// <summary>
        /// Until when the previous secret key works, or null when there is none.
        /// </summary>
        public DateTime? PreviousSecretExpiresUtc { get; set; } = null;

        /// <summary>
        /// False when the publisher disabled the server.
        /// </summary>
        public bool Active { get; set; } = true;

        /// <summary>
        /// Devices registered.
        /// </summary>
        public long DeviceCount { get; set; } = 0;

        /// <summary>
        /// Devices that can get pushes.
        /// </summary>
        public long ActiveDeviceCount { get; set; } = 0;

        /// <summary>
        /// When the server registered.
        /// </summary>
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// When the server last called the relay.
        /// </summary>
        public DateTime? LastUsedUtc { get; set; } = null;
    }
}

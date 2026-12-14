namespace Wink.Relay.Core.Responses
{
    using System;

    /// <summary>
    /// What the relay keeps about the calling server, without secrets. Answer to GET /v1.0/servers/self.
    /// </summary>
    public class ServerSelfResponse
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
        /// Name sent at registration.
        /// </summary>
        public string Name { get; set; } = String.Empty;

        /// <summary>
        /// Version sent at registration.
        /// </summary>
        public string? Version { get; set; } = null;

        /// <summary>
        /// Last four characters of the current secret key.
        /// </summary>
        public string? SecretLastFour { get; set; } = null;

        /// <summary>
        /// When the previous secret key stops working, after a rotation. Null when there is none.
        /// </summary>
        public DateTime? PreviousSecretExpiresUtc { get; set; } = null;

        /// <summary>
        /// Always true: a disabled server cannot read this.
        /// </summary>
        public bool Active { get; set; } = true;

        /// <summary>
        /// Devices registered, active or not.
        /// </summary>
        public long DeviceCount { get; set; } = 0;

        /// <summary>
        /// Devices that can receive alerts.
        /// </summary>
        public long ActiveDeviceCount { get; set; } = 0;

        /// <summary>
        /// Registration time.
        /// </summary>
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Last signed request before this one, updated at most once a minute.
        /// </summary>
        public DateTime? LastUsedUtc { get; set; } = null;
    }
}

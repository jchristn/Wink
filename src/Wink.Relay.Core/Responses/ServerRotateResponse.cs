namespace Wink.Relay.Core.Responses
{
    using System;

    /// <summary>
    /// Answer to POST /v1.0/servers/self/rotate. The access key stays the same; the new secret key appears here only, once.
    /// </summary>
    public class ServerRotateResponse
    {
        /// <summary>
        /// Access key, unchanged.
        /// </summary>
        public string AccessKey { get; set; } = String.Empty;

        /// <summary>
        /// New secret key.
        /// </summary>
        public string SecretKey { get; set; } = String.Empty;

        /// <summary>
        /// When the previous secret key stops working.
        /// </summary>
        public DateTime PreviousSecretExpiresUtc { get; set; } = DateTime.UtcNow;
    }
}

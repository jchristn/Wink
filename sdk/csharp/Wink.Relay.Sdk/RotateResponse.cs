namespace Wink.Relay.Sdk
{
    using System;

    /// <summary>
    /// Answer to POST /v1.0/servers/self/rotate. The new secret key is shown only here: store it.
    /// </summary>
    public class RotateResponse
    {
        /// <summary>
        /// Access key. It does not change.
        /// </summary>
        public string AccessKey { get; set; } = String.Empty;

        /// <summary>
        /// New secret key.
        /// </summary>
        public string SecretKey { get; set; } = String.Empty;

        /// <summary>
        /// Until when the previous secret key still works.
        /// </summary>
        public DateTime PreviousSecretExpiresUtc { get; set; } = DateTime.UtcNow;
    }
}

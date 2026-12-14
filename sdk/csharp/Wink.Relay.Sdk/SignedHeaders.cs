namespace Wink.Relay.Sdk
{
    using System;

    /// <summary>
    /// The four headers of a signed request.
    /// </summary>
    public class SignedHeaders
    {
        /// <summary>
        /// Value of x-access-key.
        /// </summary>
        public string AccessKey { get; set; } = String.Empty;

        /// <summary>
        /// Value of x-date: RFC 3339 time in UTC.
        /// </summary>
        public string Date { get; set; } = String.Empty;

        /// <summary>
        /// Value of x-nonce: 16 random bytes in base64url.
        /// </summary>
        public string Nonce { get; set; } = String.Empty;

        /// <summary>
        /// Value of x-signature: HMAC-SHA256 of the canonical request in base64url.
        /// </summary>
        public string Signature { get; set; } = String.Empty;
    }
}

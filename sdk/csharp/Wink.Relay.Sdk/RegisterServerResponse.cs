namespace Wink.Relay.Sdk
{
    using System;

    /// <summary>
    /// Answer to POST /v1.0/servers. The secret key is shown only here: store it.
    /// </summary>
    public class RegisterServerResponse
    {
        /// <summary>
        /// Server identifier.
        /// </summary>
        public string ServerId { get; set; } = String.Empty;

        /// <summary>
        /// Access key, sent with every request.
        /// </summary>
        public string AccessKey { get; set; } = String.Empty;

        /// <summary>
        /// Secret key, which signs every request and is never sent.
        /// </summary>
        public string SecretKey { get; set; } = String.Empty;

        /// <summary>
        /// When the server registered.
        /// </summary>
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    }
}

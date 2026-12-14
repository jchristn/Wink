namespace Wink.Relay.Core.Responses
{
    using System;

    /// <summary>
    /// Answer to POST /v1.0/servers. The secret key appears here only, once.
    /// </summary>
    public class ServerRegisterResponse
    {
        /// <summary>
        /// Server identifier (prefix "srv_").
        /// </summary>
        public string ServerId { get; set; } = String.Empty;

        /// <summary>
        /// Access key, sent as x-access-key on every signed request.
        /// </summary>
        public string AccessKey { get; set; } = String.Empty;

        /// <summary>
        /// Secret key that signs requests. Keep it secret: it is never shown again.
        /// </summary>
        public string SecretKey { get; set; } = String.Empty;

        /// <summary>
        /// Registration time.
        /// </summary>
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    }
}

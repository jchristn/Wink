namespace Wink.Core.Responses
{
    using System;

    /// <summary>
    /// A new session.
    /// </summary>
    public class TokenResponse
    {
        /// <summary>
        /// Session token. Send it as "Authorization: Bearer" or x-token.
        /// </summary>
        public string Token { get; set; } = String.Empty;

        /// <summary>
        /// Expiry.
        /// </summary>
        public DateTime ExpiresUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Session identifier.
        /// </summary>
        public string SessionId { get; set; } = String.Empty;

        /// <summary>
        /// Who signed in.
        /// </summary>
        public string? PrincipalName { get; set; } = null;
    }
}

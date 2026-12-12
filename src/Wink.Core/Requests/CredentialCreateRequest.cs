namespace Wink.Core.Requests
{
    using System;

    /// <summary>
    /// Creates a credential.
    /// </summary>
    public class CredentialCreateRequest
    {
        /// <summary>
        /// Owning user. Default: the caller.
        /// </summary>
        public string? UserId { get; set; } = null;

        /// <summary>
        /// Display name.
        /// </summary>
        public string Name { get; set; } = String.Empty;

        /// <summary>
        /// Expiry, or null for none.
        /// </summary>
        public DateTime? ExpiresUtc { get; set; } = null;

    }
}

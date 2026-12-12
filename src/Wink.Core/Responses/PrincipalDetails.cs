namespace Wink.Core.Responses
{
    using System;
    using System.Collections.Generic;
    using Wink.Core.Enums;

    /// <summary>
    /// The caller, as the server sees it.
    /// </summary>
    public class PrincipalDetails
    {
        /// <summary>
        /// Kind of principal.
        /// </summary>
        public PrincipalTypeEnum PrincipalType { get; set; } = PrincipalTypeEnum.User;

        /// <summary>
        /// Identifier.
        /// </summary>
        public string PrincipalId { get; set; } = String.Empty;

        /// <summary>
        /// Email address or credential name.
        /// </summary>
        public string? PrincipalName { get; set; } = null;

        /// <summary>
        /// How the caller signed in.
        /// </summary>
        public AuthSchemeEnum Scheme { get; set; } = AuthSchemeEnum.None;

        /// <summary>
        /// Session identifier.
        /// </summary>
        public string? SessionId { get; set; } = null;

        /// <summary>
        /// Session expiry.
        /// </summary>
        public DateTime? ExpiresUtc { get; set; } = null;

        /// <summary>
        /// True while the user still has the password Wink was installed with.
        /// </summary>
        public bool PasswordIsDefault { get; set; } = false;

    }
}

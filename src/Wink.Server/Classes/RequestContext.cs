namespace Wink.Server.Classes
{
    using System;
    using System.Collections.Generic;
    using Wink.Core.Enums;

    /// <summary>
    /// What the server knows about a request: and who sent it.
    /// </summary>
    public class RequestContext
    {
        #region Public-Members

        /// <summary>
        /// Request identifier, echoed in the x-request-id header.
        /// </summary>
        public string RequestId { get; set; } = String.Empty;

        /// <summary>
        /// When the request arrived.
        /// </summary>
        public DateTime ReceivedUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Caller address.
        /// </summary>
        public string? SourceIp { get; set; } = null;

        /// <summary>
        /// HTTP method.
        /// </summary>
        public string? Method { get; set; } = null;

        /// <summary>
        /// HTTP path.
        /// </summary>
        public string? Path { get; set; } = null;

        /// <summary>
        /// True once the caller has proved its identity.
        /// </summary>
        public bool IsAuthenticated { get; set; } = false;

        /// <summary>
        /// How the caller proved its identity.
        /// </summary>
        public AuthSchemeEnum Scheme { get; set; } = AuthSchemeEnum.None;

        /// <summary>
        /// Kind of caller.
        /// </summary>
        public PrincipalTypeEnum PrincipalType { get; set; } = PrincipalTypeEnum.User;

        /// <summary>
        /// Caller identifier: a user or credential identifier.
        /// </summary>
        public string? PrincipalId { get; set; } = null;

        /// <summary>
        /// Caller name, for people to read.
        /// </summary>
        public string? PrincipalName { get; set; } = null;

        /// <summary>
        /// User behind the request. For a credential this is its owner. Null for the system administrator key.
        /// </summary>
        public string? UserId { get; set; } = null;

        /// <summary>
        /// Session identifier, when a session token was used.
        /// </summary>
        public string? SessionId { get; set; } = null;

        /// <summary>
        /// Session expiry, when a session token was used.
        /// </summary>
        public DateTime? ExpiresUtc { get; set; } = null;

        #endregion

        #region Public-Methods

        #endregion
    }
}

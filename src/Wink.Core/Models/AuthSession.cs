namespace Wink.Core.Models
{
    using System;
    using Wink.Core.Enums;
    using Wink.Core.Helpers;

    /// <summary>
    /// A revocable sign-in session behind a bearer token.
    /// </summary>
    public class AuthSession
    {
        #region Public-Members

        /// <summary>
        /// Record identifier.
        /// </summary>
        public string Id
        {
            get
            {
                return _Id;
            }
            set
            {
                if (String.IsNullOrWhiteSpace(value)) throw new ArgumentNullException(nameof(Id));
                _Id = value;
            }
        }

        /// <summary>
        /// User identifier. For a credential session this is the owning user.
        /// </summary>
        public string UserId { get; set; } = String.Empty;

        /// <summary>
        /// Credential identifier when a credential created the session.
        /// </summary>
        public string? CredentialId { get; set; } = null;

        /// <summary>
        /// Kind of principal.
        /// </summary>
        public PrincipalTypeEnum PrincipalType { get; set; } = PrincipalTypeEnum.User;

        /// <summary>
        /// Scheme that created the session.
        /// </summary>
        public AuthSchemeEnum Scheme { get; set; } = AuthSchemeEnum.Password;

        /// <summary>
        /// Address the session was created from.
        /// </summary>
        public string? SourceIp { get; set; } = null;

        /// <summary>
        /// User agent the session was created from.
        /// </summary>
        public string? UserAgent { get; set; } = null;

        /// <summary>
        /// Expiry.
        /// </summary>
        public DateTime ExpiresUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Last use.
        /// </summary>
        public DateTime? LastUsedUtc { get; set; } = null;

        /// <summary>
        /// Revocation time, or null when not revoked.
        /// </summary>
        public DateTime? RevokedUtc { get; set; } = null;

        /// <summary>
        /// Why the session was revoked.
        /// </summary>
        public string? RevocationReason { get; set; } = null;

        /// <summary>
        /// True when the record is in effect.
        /// </summary>
        public bool Active { get; set; } = true;

        /// <summary>
        /// When the record was created.
        /// </summary>
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// When the record was last changed.
        /// </summary>
        public DateTime LastUpdateUtc { get; set; } = DateTime.UtcNow;

        #endregion

        #region Private-Members

        private string _Id = IdGenerator.Generate("ses_");

        #endregion
    }
}

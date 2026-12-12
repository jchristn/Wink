namespace Wink.Core.Models
{
    using System;
    using Wink.Core.Enums;
    using Wink.Core.Helpers;

    /// <summary>
    /// A security event: sign-in, denial, or a change to an identity or permission record.
    /// </summary>
    public class AuditRecord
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
        /// Kind of event.
        /// </summary>
        public AuditEventTypeEnum EventType { get; set; } = AuditEventTypeEnum.LoginSuccess;

        /// <summary>
        /// Success, Failure, or Denied.
        /// </summary>
        public AuditOutcomeEnum Outcome { get; set; } = AuditOutcomeEnum.Success;

        /// <summary>
        /// Kind of principal.
        /// </summary>
        public PrincipalTypeEnum PrincipalType { get; set; } = PrincipalTypeEnum.User;

        /// <summary>
        /// Principal identifier, when known.
        /// </summary>
        public string? PrincipalId { get; set; } = null;

        /// <summary>
        /// Principal name, when known.
        /// </summary>
        public string? PrincipalName { get; set; } = null;

        /// <summary>
        /// Kind of resource.
        /// </summary>
        public ResourceTypeEnum ResourceType { get; set; } = ResourceTypeEnum.All;

        /// <summary>
        /// Operation attempted.
        /// </summary>
        public OperationTypeEnum Operation { get; set; } = OperationTypeEnum.Read;

        /// <summary>
        /// Resource identifier, when known.
        /// </summary>
        public string? ResourceId { get; set; } = null;

        /// <summary>
        /// Explanation.
        /// </summary>
        public string? Reason { get; set; } = null;

        /// <summary>
        /// Caller address.
        /// </summary>
        public string? SourceIp { get; set; } = null;

        /// <summary>
        /// Request identifier.
        /// </summary>
        public string? RequestId { get; set; } = null;

        /// <summary>
        /// HTTP method.
        /// </summary>
        public string? Method { get; set; } = null;

        /// <summary>
        /// HTTP path.
        /// </summary>
        public string? Path { get; set; } = null;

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

        private string _Id = IdGenerator.Generate("aud_");

        #endregion
    }
}

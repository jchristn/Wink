namespace Wink.Relay.Core.Models
{
    using System;
    using Wink.Relay.Core.Enums;
    using Wink.Relay.Core.Helpers;

    /// <summary>
    /// A security event: registrations, rotations, lockouts, and every use of the admin key.
    /// </summary>
    public class AuditRecord
    {
        #region Public-Members

        /// <summary>
        /// Identifier (prefix "aud_").
        /// </summary>
        public string Id { get; set; } = IdGenerator.Generate(Constants.AuditIdPrefix);

        /// <summary>
        /// Kind of event.
        /// </summary>
        public AuditEventTypeEnum EventType { get; set; } = AuditEventTypeEnum.AdminAccess;

        /// <summary>
        /// Who acted: "admin", a server identifier, an access key, or "anonymous".
        /// </summary>
        public string? Principal { get; set; } = null;

        /// <summary>
        /// Caller address.
        /// </summary>
        public string? SourceIp { get; set; } = null;

        /// <summary>
        /// Request identifier.
        /// </summary>
        public string? RequestId { get; set; } = null;

        /// <summary>
        /// Record the event is about.
        /// </summary>
        public string? ResourceId { get; set; } = null;

        /// <summary>
        /// Outcome.
        /// </summary>
        public AuditResultEnum Result { get; set; } = AuditResultEnum.Success;

        /// <summary>
        /// Details for people to read.
        /// </summary>
        public string? Detail { get; set; } = null;

        /// <summary>
        /// Creation time.
        /// </summary>
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Last change.
        /// </summary>
        public DateTime LastUpdateUtc { get; set; } = DateTime.UtcNow;

        #endregion
    }
}

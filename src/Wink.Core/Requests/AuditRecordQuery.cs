namespace Wink.Core.Requests
{
    using Wink.Core.Enums;

    /// <summary>
    /// Paging and filters for auditrecords.
    /// </summary>
    public class AuditRecordQuery : EnumerationQuery
    {
        /// <summary>
        /// Match the kind of event.
        /// </summary>
        public AuditEventTypeEnum? EventType { get; set; } = null;

        /// <summary>
        /// Match the outcome.
        /// </summary>
        public AuditOutcomeEnum? Outcome { get; set; } = null;

        /// <summary>
        /// Match the principal.
        /// </summary>
        public string? PrincipalId { get; set; } = null;
    }
}

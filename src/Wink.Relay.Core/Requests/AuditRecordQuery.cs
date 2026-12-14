namespace Wink.Relay.Core.Requests
{
    using Wink.Relay.Core.Enums;

    /// <summary>
    /// Paging and filters for audit records. Search matches the principal and the detail.
    /// </summary>
    public class AuditRecordQuery : EnumerationQuery
    {
        /// <summary>
        /// Only this kind of event.
        /// </summary>
        public AuditEventTypeEnum? EventType { get; set; } = null;

        /// <summary>
        /// Only this outcome.
        /// </summary>
        public AuditResultEnum? Result { get; set; } = null;

        /// <summary>
        /// Only records about this resource.
        /// </summary>
        public string? ResourceId { get; set; } = null;
    }
}

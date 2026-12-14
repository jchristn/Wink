namespace Wink.Relay.Core.Enums
{
    /// <summary>
    /// Outcome of an audited action.
    /// </summary>
    public enum AuditResultEnum
    {
        /// <summary>
        /// The action succeeded.
        /// </summary>
        Success,

        /// <summary>
        /// The action failed or was refused.
        /// </summary>
        Failure
    }
}

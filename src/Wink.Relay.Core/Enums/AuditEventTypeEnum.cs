namespace Wink.Relay.Core.Enums
{
    /// <summary>
    /// Kinds of audit records.
    /// </summary>
    public enum AuditEventTypeEnum
    {
        /// <summary>
        /// A Wink server registered.
        /// </summary>
        ServerRegistered,

        /// <summary>
        /// A registration was refused by the per-address limit.
        /// </summary>
        RegistrationLimited,

        /// <summary>
        /// A server rotated its secret key.
        /// </summary>
        ServerRotated,

        /// <summary>
        /// A server was deleted, by itself or by the publisher.
        /// </summary>
        ServerDeleted,

        /// <summary>
        /// The publisher changed a server, such as disabling it.
        /// </summary>
        ServerChanged,

        /// <summary>
        /// An access key was locked out after too many failed signatures.
        /// </summary>
        AuthLockout,

        /// <summary>
        /// The admin key was used.
        /// </summary>
        AdminAccess,

        /// <summary>
        /// An admin request was refused.
        /// </summary>
        AdminDenied,

        /// <summary>
        /// Settings were changed.
        /// </summary>
        SettingsChanged,

        /// <summary>
        /// A restart was requested.
        /// </summary>
        ServerRestart,

        /// <summary>
        /// Audit records were deleted.
        /// </summary>
        AuditDeleted
    }
}

namespace Wink.Core.Enums
{
    /// <summary>
    /// Kind of security event.
    /// </summary>
    public enum AuditEventTypeEnum
    {
        /// <summary>
        /// Sign-in succeeded.
        /// </summary>
        LoginSuccess,

        /// <summary>
        /// Sign-in failed.
        /// </summary>
        LoginFailure,

        /// <summary>
        /// Session ended by its owner.
        /// </summary>
        Logout,

        /// <summary>
        /// Session revoked.
        /// </summary>
        SessionRevoked,

        /// <summary>
        /// A request was refused.
        /// </summary>
        AuthorizationDenied,

        /// <summary>
        /// A user or credential changed.
        /// </summary>
        IdentityChanged,

        /// <summary>
        /// Server settings changed.
        /// </summary>
        SettingsChanged,

        /// <summary>
        /// A restart was requested.
        /// </summary>
        ServerRestart
    }
}

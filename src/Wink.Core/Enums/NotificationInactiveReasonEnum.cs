namespace Wink.Core.Enums
{
    /// <summary>
    /// Why a phone no longer gets alerts.
    /// </summary>
    public enum NotificationInactiveReasonEnum
    {
        /// <summary>
        /// Apple or Google no longer accept its push token. The app registers again when it opens.
        /// </summary>
        TokenExpired,

        /// <summary>
        /// The person signed out of the app.
        /// </summary>
        SignedOut,

        /// <summary>
        /// Removed from the dashboard.
        /// </summary>
        Removed
    }
}

namespace Wink.Core.Requests
{
    /// <summary>
    /// Paging and filters for sessions.
    /// </summary>
    public class AuthSessionQuery : EnumerationQuery
    {
        /// <summary>
        /// Match the user.
        /// </summary>
        public string? UserId { get; set; } = null;

        /// <summary>
        /// Match the active flag.
        /// </summary>
        public bool? Active { get; set; } = null;
    }
}

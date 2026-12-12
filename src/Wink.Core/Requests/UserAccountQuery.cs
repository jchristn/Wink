namespace Wink.Core.Requests
{
    /// <summary>
    /// Paging and filters for users.
    /// </summary>
    public class UserAccountQuery : EnumerationQuery
    {
        /// <summary>
        /// Match the active flag.
        /// </summary>
        public bool? Active { get; set; } = null;
    }
}

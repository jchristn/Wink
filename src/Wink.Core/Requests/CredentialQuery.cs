namespace Wink.Core.Requests
{
    /// <summary>
    /// Paging and filters for credentials.
    /// </summary>
    public class CredentialQuery : EnumerationQuery
    {
        /// <summary>
        /// Match the owning user.
        /// </summary>
        public string? UserId { get; set; } = null;
    }
}

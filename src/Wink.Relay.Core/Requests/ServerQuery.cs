namespace Wink.Relay.Core.Requests
{
    /// <summary>
    /// Paging and filters for registered servers. Search matches the name.
    /// </summary>
    public class ServerQuery : EnumerationQuery
    {
        /// <summary>
        /// Only active (true) or disabled (false) servers. Null for both.
        /// </summary>
        public bool? Active { get; set; } = null;
    }
}

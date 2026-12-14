namespace Wink.Relay.Sdk
{
    /// <summary>
    /// Order of a page.
    /// </summary>
    public enum EnumerationOrderEnum
    {
        /// <summary>
        /// Oldest first.
        /// </summary>
        CreatedAscending,

        /// <summary>
        /// Newest first.
        /// </summary>
        CreatedDescending,

        /// <summary>
        /// By name, A to Z, where records have a name.
        /// </summary>
        NameAscending,

        /// <summary>
        /// By name, Z to A, where records have a name.
        /// </summary>
        NameDescending
    }
}

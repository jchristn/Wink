namespace Wink.Relay.Core.Database.Sqlite.Implementations
{
    using Wink.Relay.Core.Database.Common;

    /// <summary>
    /// SQLite storage methods for request history.
    /// </summary>
    public class RequestHistoryMethods : RequestHistoryMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public RequestHistoryMethods(SqliteDatabaseDriver driver) : base(driver)
        {
        }
    }
}

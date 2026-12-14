namespace Wink.Relay.Core.Database.Sqlite.Implementations
{
    using Wink.Relay.Core.Database.Common;

    /// <summary>
    /// SQLite storage methods for registered servers.
    /// </summary>
    public class RegisteredServerMethods : RegisteredServerMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public RegisteredServerMethods(SqliteDatabaseDriver driver) : base(driver)
        {
        }
    }
}

namespace Wink.Relay.Core.Database.Sqlite.Implementations
{
    using Wink.Relay.Core.Database.Common;

    /// <summary>
    /// SQLite storage methods for nonces.
    /// </summary>
    public class NonceMethods : NonceMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public NonceMethods(SqliteDatabaseDriver driver) : base(driver)
        {
        }
    }
}

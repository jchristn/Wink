namespace Wink.Core.Database.Sqlite.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// SQLite storage methods for sessions.
    /// </summary>
    public class AuthSessionMethods : AuthSessionMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public AuthSessionMethods(SqliteDatabaseDriver driver) : base(driver)
        {
        }
    }
}

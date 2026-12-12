namespace Wink.Core.Database.Postgresql.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// Postgresql storage methods for sessions.
    /// </summary>
    public class AuthSessionMethods : AuthSessionMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public AuthSessionMethods(PostgresqlDatabaseDriver driver) : base(driver)
        {
        }
    }
}

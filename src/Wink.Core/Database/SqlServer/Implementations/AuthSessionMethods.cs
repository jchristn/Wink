namespace Wink.Core.Database.SqlServer.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// SqlServer storage methods for sessions.
    /// </summary>
    public class AuthSessionMethods : AuthSessionMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public AuthSessionMethods(SqlServerDatabaseDriver driver) : base(driver)
        {
        }
    }
}

namespace Wink.Core.Database.Mysql.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// Mysql storage methods for sessions.
    /// </summary>
    public class AuthSessionMethods : AuthSessionMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public AuthSessionMethods(MysqlDatabaseDriver driver) : base(driver)
        {
        }
    }
}

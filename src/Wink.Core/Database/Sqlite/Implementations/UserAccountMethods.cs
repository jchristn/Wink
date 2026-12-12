namespace Wink.Core.Database.Sqlite.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// SQLite storage methods for users.
    /// </summary>
    public class UserAccountMethods : UserAccountMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public UserAccountMethods(SqliteDatabaseDriver driver) : base(driver)
        {
        }
    }
}

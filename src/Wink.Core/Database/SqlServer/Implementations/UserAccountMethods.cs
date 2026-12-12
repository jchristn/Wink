namespace Wink.Core.Database.SqlServer.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// SqlServer storage methods for users.
    /// </summary>
    public class UserAccountMethods : UserAccountMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public UserAccountMethods(SqlServerDatabaseDriver driver) : base(driver)
        {
        }
    }
}

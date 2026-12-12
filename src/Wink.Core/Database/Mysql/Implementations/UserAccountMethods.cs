namespace Wink.Core.Database.Mysql.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// Mysql storage methods for users.
    /// </summary>
    public class UserAccountMethods : UserAccountMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public UserAccountMethods(MysqlDatabaseDriver driver) : base(driver)
        {
        }
    }
}

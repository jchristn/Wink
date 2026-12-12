namespace Wink.Core.Database.Postgresql.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// Postgresql storage methods for users.
    /// </summary>
    public class UserAccountMethods : UserAccountMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public UserAccountMethods(PostgresqlDatabaseDriver driver) : base(driver)
        {
        }
    }
}

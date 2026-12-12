namespace Wink.Core.Database.Mysql.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// Mysql storage methods for credentials.
    /// </summary>
    public class CredentialMethods : CredentialMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public CredentialMethods(MysqlDatabaseDriver driver) : base(driver)
        {
        }
    }
}

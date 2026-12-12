namespace Wink.Core.Database.Postgresql.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// Postgresql storage methods for credentials.
    /// </summary>
    public class CredentialMethods : CredentialMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public CredentialMethods(PostgresqlDatabaseDriver driver) : base(driver)
        {
        }
    }
}

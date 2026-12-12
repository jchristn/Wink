namespace Wink.Core.Database.SqlServer.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// SqlServer storage methods for credentials.
    /// </summary>
    public class CredentialMethods : CredentialMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public CredentialMethods(SqlServerDatabaseDriver driver) : base(driver)
        {
        }
    }
}

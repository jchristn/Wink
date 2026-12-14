namespace Wink.Relay.Core.Database.Sqlite.Implementations
{
    using Wink.Relay.Core.Database.Common;

    /// <summary>
    /// SQLite storage methods for audit records.
    /// </summary>
    public class AuditRecordMethods : AuditRecordMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public AuditRecordMethods(SqliteDatabaseDriver driver) : base(driver)
        {
        }
    }
}

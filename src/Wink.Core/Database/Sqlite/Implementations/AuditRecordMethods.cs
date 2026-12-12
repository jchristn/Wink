namespace Wink.Core.Database.Sqlite.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// SQLite storage methods for auditrecords.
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

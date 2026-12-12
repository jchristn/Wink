namespace Wink.Core.Database.Postgresql.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// Postgresql storage methods for auditrecords.
    /// </summary>
    public class AuditRecordMethods : AuditRecordMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public AuditRecordMethods(PostgresqlDatabaseDriver driver) : base(driver)
        {
        }
    }
}

namespace Wink.Core.Database.Mysql.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// Mysql storage methods for auditrecords.
    /// </summary>
    public class AuditRecordMethods : AuditRecordMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public AuditRecordMethods(MysqlDatabaseDriver driver) : base(driver)
        {
        }
    }
}

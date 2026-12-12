namespace Wink.Core.Database.SqlServer.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// SqlServer storage methods for auditrecords.
    /// </summary>
    public class AuditRecordMethods : AuditRecordMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public AuditRecordMethods(SqlServerDatabaseDriver driver) : base(driver)
        {
        }
    }
}

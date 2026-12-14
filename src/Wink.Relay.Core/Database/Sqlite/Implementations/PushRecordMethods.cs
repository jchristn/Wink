namespace Wink.Relay.Core.Database.Sqlite.Implementations
{
    using Wink.Relay.Core.Database.Common;

    /// <summary>
    /// SQLite storage methods for push records.
    /// </summary>
    public class PushRecordMethods : PushRecordMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public PushRecordMethods(SqliteDatabaseDriver driver) : base(driver)
        {
        }
    }
}

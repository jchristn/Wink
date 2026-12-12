namespace Wink.Core.Database.Mysql.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// Mysql storage methods for recordings.
    /// </summary>
    public class RecordingMethods : RecordingMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public RecordingMethods(MysqlDatabaseDriver driver) : base(driver)
        {
        }
    }
}

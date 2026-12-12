namespace Wink.Core.Database.Sqlite.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// SQLite storage methods for recordings.
    /// </summary>
    public class RecordingMethods : RecordingMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public RecordingMethods(SqliteDatabaseDriver driver) : base(driver)
        {
        }
    }
}

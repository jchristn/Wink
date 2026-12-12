namespace Wink.Core.Database.SqlServer.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// SqlServer storage methods for recordings.
    /// </summary>
    public class RecordingMethods : RecordingMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public RecordingMethods(SqlServerDatabaseDriver driver) : base(driver)
        {
        }
    }
}

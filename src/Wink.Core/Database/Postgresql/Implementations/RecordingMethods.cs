namespace Wink.Core.Database.Postgresql.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// Postgresql storage methods for recordings.
    /// </summary>
    public class RecordingMethods : RecordingMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public RecordingMethods(PostgresqlDatabaseDriver driver) : base(driver)
        {
        }
    }
}

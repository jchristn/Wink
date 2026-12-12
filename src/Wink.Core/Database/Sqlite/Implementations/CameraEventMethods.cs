namespace Wink.Core.Database.Sqlite.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// SQLite storage methods for events.
    /// </summary>
    public class CameraEventMethods : CameraEventMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public CameraEventMethods(SqliteDatabaseDriver driver) : base(driver)
        {
        }
    }
}

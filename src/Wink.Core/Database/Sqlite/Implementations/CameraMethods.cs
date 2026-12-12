namespace Wink.Core.Database.Sqlite.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// SQLite storage methods for cameras.
    /// </summary>
    public class CameraMethods : CameraMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public CameraMethods(SqliteDatabaseDriver driver) : base(driver)
        {
        }
    }
}

namespace Wink.Core.Database.Sqlite.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// SQLite storage methods for clips.
    /// </summary>
    public class ClipMethods : ClipMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public ClipMethods(SqliteDatabaseDriver driver) : base(driver)
        {
        }
    }
}

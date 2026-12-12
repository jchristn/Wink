namespace Wink.Core.Database.Sqlite.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// SQLite storage methods for AI connections.
    /// </summary>
    public class AiConnectionMethods : AiConnectionMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public AiConnectionMethods(SqliteDatabaseDriver driver) : base(driver)
        {
        }
    }
}

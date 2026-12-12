namespace Wink.Core.Database.SqlServer.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// SqlServer storage methods for AI connections.
    /// </summary>
    public class AiConnectionMethods : AiConnectionMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public AiConnectionMethods(SqlServerDatabaseDriver driver) : base(driver)
        {
        }
    }
}

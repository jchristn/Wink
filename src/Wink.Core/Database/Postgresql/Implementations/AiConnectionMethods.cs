namespace Wink.Core.Database.Postgresql.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// Postgresql storage methods for AI connections.
    /// </summary>
    public class AiConnectionMethods : AiConnectionMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public AiConnectionMethods(PostgresqlDatabaseDriver driver) : base(driver)
        {
        }
    }
}

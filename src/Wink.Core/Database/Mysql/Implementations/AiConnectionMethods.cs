namespace Wink.Core.Database.Mysql.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// Mysql storage methods for AI connections.
    /// </summary>
    public class AiConnectionMethods : AiConnectionMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public AiConnectionMethods(MysqlDatabaseDriver driver) : base(driver)
        {
        }
    }
}

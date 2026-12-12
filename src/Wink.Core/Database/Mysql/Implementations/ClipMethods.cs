namespace Wink.Core.Database.Mysql.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// Mysql storage methods for clips.
    /// </summary>
    public class ClipMethods : ClipMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public ClipMethods(MysqlDatabaseDriver driver) : base(driver)
        {
        }
    }
}

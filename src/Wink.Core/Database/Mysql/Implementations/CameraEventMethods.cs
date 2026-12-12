namespace Wink.Core.Database.Mysql.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// Mysql storage methods for events.
    /// </summary>
    public class CameraEventMethods : CameraEventMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public CameraEventMethods(MysqlDatabaseDriver driver) : base(driver)
        {
        }
    }
}

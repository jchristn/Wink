namespace Wink.Core.Database.Mysql.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// Mysql storage methods for phones that get alerts.
    /// </summary>
    public class NotificationDeviceMethods : NotificationDeviceMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public NotificationDeviceMethods(MysqlDatabaseDriver driver) : base(driver)
        {
        }
    }
}

namespace Wink.Core.Database.Mysql.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// Mysql storage methods for alerts sent.
    /// </summary>
    public class NotificationDeliveryMethods : NotificationDeliveryMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public NotificationDeliveryMethods(MysqlDatabaseDriver driver) : base(driver)
        {
        }
    }
}

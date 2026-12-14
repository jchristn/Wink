namespace Wink.Core.Database.Mysql.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// Mysql storage methods for alert channels.
    /// </summary>
    public class NotificationChannelMethods : NotificationChannelMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public NotificationChannelMethods(MysqlDatabaseDriver driver) : base(driver)
        {
        }
    }
}

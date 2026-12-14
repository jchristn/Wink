namespace Wink.Core.Database.Sqlite.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// SQLite storage methods for alerts sent.
    /// </summary>
    public class NotificationDeliveryMethods : NotificationDeliveryMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public NotificationDeliveryMethods(SqliteDatabaseDriver driver) : base(driver)
        {
        }
    }
}

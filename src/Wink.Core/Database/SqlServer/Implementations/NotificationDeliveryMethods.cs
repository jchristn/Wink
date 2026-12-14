namespace Wink.Core.Database.SqlServer.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// SqlServer storage methods for alerts sent.
    /// </summary>
    public class NotificationDeliveryMethods : NotificationDeliveryMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public NotificationDeliveryMethods(SqlServerDatabaseDriver driver) : base(driver)
        {
        }
    }
}

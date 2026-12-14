namespace Wink.Core.Database.Postgresql.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// Postgresql storage methods for alerts sent.
    /// </summary>
    public class NotificationDeliveryMethods : NotificationDeliveryMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public NotificationDeliveryMethods(PostgresqlDatabaseDriver driver) : base(driver)
        {
        }
    }
}

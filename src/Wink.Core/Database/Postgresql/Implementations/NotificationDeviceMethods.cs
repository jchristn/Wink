namespace Wink.Core.Database.Postgresql.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// Postgresql storage methods for phones that get alerts.
    /// </summary>
    public class NotificationDeviceMethods : NotificationDeviceMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public NotificationDeviceMethods(PostgresqlDatabaseDriver driver) : base(driver)
        {
        }
    }
}

namespace Wink.Core.Database.SqlServer.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// SqlServer storage methods for phones that get alerts.
    /// </summary>
    public class NotificationDeviceMethods : NotificationDeviceMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public NotificationDeviceMethods(SqlServerDatabaseDriver driver) : base(driver)
        {
        }
    }
}

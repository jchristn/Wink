namespace Wink.Core.Database.Sqlite.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// SQLite storage methods for phones that get alerts.
    /// </summary>
    public class NotificationDeviceMethods : NotificationDeviceMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public NotificationDeviceMethods(SqliteDatabaseDriver driver) : base(driver)
        {
        }
    }
}

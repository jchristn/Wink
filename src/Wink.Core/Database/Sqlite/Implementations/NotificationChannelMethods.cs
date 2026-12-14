namespace Wink.Core.Database.Sqlite.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// SQLite storage methods for alert channels.
    /// </summary>
    public class NotificationChannelMethods : NotificationChannelMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public NotificationChannelMethods(SqliteDatabaseDriver driver) : base(driver)
        {
        }
    }
}

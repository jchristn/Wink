namespace Wink.Core.Database.SqlServer.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// SqlServer storage methods for alert channels.
    /// </summary>
    public class NotificationChannelMethods : NotificationChannelMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public NotificationChannelMethods(SqlServerDatabaseDriver driver) : base(driver)
        {
        }
    }
}

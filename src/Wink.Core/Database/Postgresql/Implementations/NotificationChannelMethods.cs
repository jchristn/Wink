namespace Wink.Core.Database.Postgresql.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// Postgresql storage methods for alert channels.
    /// </summary>
    public class NotificationChannelMethods : NotificationChannelMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public NotificationChannelMethods(PostgresqlDatabaseDriver driver) : base(driver)
        {
        }
    }
}

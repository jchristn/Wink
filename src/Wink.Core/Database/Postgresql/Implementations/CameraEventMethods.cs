namespace Wink.Core.Database.Postgresql.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// Postgresql storage methods for events.
    /// </summary>
    public class CameraEventMethods : CameraEventMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public CameraEventMethods(PostgresqlDatabaseDriver driver) : base(driver)
        {
        }
    }
}

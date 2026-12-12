namespace Wink.Core.Database.SqlServer.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// SqlServer storage methods for events.
    /// </summary>
    public class CameraEventMethods : CameraEventMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public CameraEventMethods(SqlServerDatabaseDriver driver) : base(driver)
        {
        }
    }
}

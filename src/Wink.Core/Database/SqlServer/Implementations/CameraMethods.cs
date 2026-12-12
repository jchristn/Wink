namespace Wink.Core.Database.SqlServer.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// SqlServer storage methods for cameras.
    /// </summary>
    public class CameraMethods : CameraMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public CameraMethods(SqlServerDatabaseDriver driver) : base(driver)
        {
        }
    }
}

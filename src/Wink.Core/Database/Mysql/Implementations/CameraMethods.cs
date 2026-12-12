namespace Wink.Core.Database.Mysql.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// Mysql storage methods for cameras.
    /// </summary>
    public class CameraMethods : CameraMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public CameraMethods(MysqlDatabaseDriver driver) : base(driver)
        {
        }
    }
}

namespace Wink.Core.Database.Postgresql.Implementations
{
    using Wink.Core.Database.Common;

    /// <summary>
    /// Postgresql storage methods for cameras.
    /// </summary>
    public class CameraMethods : CameraMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public CameraMethods(PostgresqlDatabaseDriver driver) : base(driver)
        {
        }
    }
}

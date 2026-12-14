namespace Wink.Relay.Core.Database.Sqlite.Implementations
{
    using Wink.Relay.Core.Database.Common;

    /// <summary>
    /// SQLite storage methods for devices.
    /// </summary>
    public class RelayDeviceMethods : RelayDeviceMethodsBase
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        public RelayDeviceMethods(SqliteDatabaseDriver driver) : base(driver)
        {
        }
    }
}

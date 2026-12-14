namespace Wink.Relay.Core.Database
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Relay.Core.Database.Sqlite;
    using Wink.Relay.Core.Settings;

    /// <summary>
    /// Creates the database driver.
    /// </summary>
    public static class DatabaseDriverFactory
    {
        /// <summary>
        /// Create a driver and apply pending migrations.
        /// </summary>
        /// <param name="settings">Settings.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Initialized driver. Dispose it when done.</returns>
        /// <exception cref="ArgumentNullException">Thrown when settings is null.</exception>
        public static async Task<DatabaseDriverBase> CreateAndInitializeAsync(DatabaseSettings settings, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(settings);
            SqliteDatabaseDriver driver = new SqliteDatabaseDriver(settings);
            try
            {
                await driver.InitializeAsync(token).ConfigureAwait(false);
                return driver;
            }
            catch
            {
                driver.Dispose();
                throw;
            }
        }
    }
}

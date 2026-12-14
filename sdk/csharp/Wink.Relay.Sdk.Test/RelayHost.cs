namespace Wink.Relay.Sdk.Test
{
    using System;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;
    using SyslogLogging;
    using global::Test.Shared;
    using Wink.Relay.Core.Settings;
    using Wink.Relay.Server;

    /// <summary>
    /// A relay in this process on a free port of 127.0.0.1, with a fake Expo and its own files.
    /// </summary>
    public sealed class RelayHost : IAsyncDisposable
    {
        #region Public-Members

        /// <summary>
        /// Admin key.
        /// </summary>
        public const string AdminKey = "sdk-test-admin-key-0123456789";

        /// <summary>
        /// Relay URL.
        /// </summary>
        public string BaseUrl
        {
            get
            {
                return Relay.BaseUrl;
            }
        }

        /// <summary>
        /// The relay.
        /// </summary>
        public RelayServer Relay { get; }

        /// <summary>
        /// The fake Expo.
        /// </summary>
        public FakeExpoPush Expo { get; }

        #endregion

        #region Private-Members

        private readonly string _Directory;
        private readonly LoggingModule _Logging;

        #endregion

        #region Constructors-and-Factories

        private RelayHost(RelayServer relay, FakeExpoPush expo, string directory, LoggingModule logging)
        {
            Relay = relay;
            Expo = expo;
            _Directory = directory;
            _Logging = logging;
        }

        /// <summary>
        /// Start a relay.
        /// </summary>
        /// <param name="configure">Changes to the settings, or null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Host.</returns>
        public static async Task<RelayHost> StartAsync(Action<RelaySettings>? configure = null, CancellationToken token = default)
        {
            string directory = Path.Combine(Path.GetTempPath(), "wink-relay-sdk-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            FakeExpoPush expo = new FakeExpoPush("sdk-test-expo-token");

            RelaySettings settings = new RelaySettings();
            settings.Rest.Hostname = "127.0.0.1";
            settings.Rest.Port = FakeExpoPush.FreePort();
            settings.Database.Filename = Path.Combine(directory, "relay.db");
            settings.Security.AdminKey = AdminKey;
            settings.Expo.AccessToken = "sdk-test-expo-token";
            settings.Expo.BaseUrl = expo.BaseUrl;
            settings.Expo.ReceiptIntervalSeconds = 3600;
            settings.Logging.ConsoleLogging = false;
            settings.Logging.LogDirectory = null;
            settings.Telemetry.Enable = false;
            configure?.Invoke(settings);

            LoggingModule logging = new LoggingModule(Path.Combine(directory, "relay.log"), FileLoggingMode.SingleLogFile, false);
            RelayServer relay = new RelayServer(new RelaySettingsManager(settings, Path.Combine(directory, "relay.json")), logging);
            await relay.StartAsync(token).ConfigureAwait(false);
            return new RelayHost(relay, expo, directory, logging);
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Stop and remove the files.
        /// </summary>
        /// <returns>Task.</returns>
        public async ValueTask DisposeAsync()
        {
            try
            {
                await Relay.StopAsync().ConfigureAwait(false);
            }
            finally
            {
                Relay.Dispose();
                Expo.Dispose();
                _Logging.Dispose();
                try
                {
                    Directory.Delete(_Directory, true);
                }
                catch (IOException)
                {
                }
            }
        }

        #endregion
    }
}

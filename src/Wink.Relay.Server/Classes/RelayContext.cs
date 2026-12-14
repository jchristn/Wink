namespace Wink.Relay.Server.Classes
{
    using System;
    using SyslogLogging;
    using Wink.Relay.Core.Database;
    using Wink.Relay.Core.Security;
    using Wink.Relay.Core.Services;
    using Wink.Relay.Core.Settings;
    using Wink.Relay.Server.Services;

    /// <summary>
    /// Services that routes use.
    /// </summary>
    public class RelayContext
    {
        #region Public-Members

        /// <summary>
        /// Settings file.
        /// </summary>
        public RelaySettingsManager SettingsManager { get; }

        /// <summary>
        /// Current settings.
        /// </summary>
        public RelaySettings Settings
        {
            get
            {
                return SettingsManager.Settings;
            }
        }

        /// <summary>
        /// Log.
        /// </summary>
        public LoggingModule Logging { get; }

        /// <summary>
        /// Database.
        /// </summary>
        public DatabaseDriverBase Database { get; }

        /// <summary>
        /// Encryption of tokens and secrets.
        /// </summary>
        public SecretProtector Protector { get; }

        /// <summary>
        /// Audit trail.
        /// </summary>
        public AuditService Audit { get; }

        /// <summary>
        /// Registered servers.
        /// </summary>
        public ServerService Servers { get; }

        /// <summary>
        /// Devices.
        /// </summary>
        public DeviceService Devices { get; }

        /// <summary>
        /// Delivers alerts.
        /// </summary>
        public NotificationService Notifications { get; }

        /// <summary>
        /// Reads receipts.
        /// </summary>
        public ReceiptService Receipts { get; }

        /// <summary>
        /// Push sender.
        /// </summary>
        public IPushSender Sender { get; }

        /// <summary>
        /// Authentication.
        /// </summary>
        public AuthenticationService Authentication { get; }

        /// <summary>
        /// When the relay started.
        /// </summary>
        public DateTime StartedUtc { get; } = DateTime.UtcNow;

        /// <summary>
        /// Asks the process to restart.
        /// </summary>
        public Action? RequestRestart { get; set; } = null;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="settings">Settings file.</param>
        /// <param name="logging">Log.</param>
        /// <param name="database">Initialized database.</param>
        /// <param name="sender">Push sender.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
        /// <exception cref="InvalidOperationException">Thrown when the encryption key is missing.</exception>
        public RelayContext(RelaySettingsManager settings, LoggingModule logging, DatabaseDriverBase database, IPushSender sender)
        {
            SettingsManager = settings ?? throw new ArgumentNullException(nameof(settings));
            Logging = logging ?? throw new ArgumentNullException(nameof(logging));
            Database = database ?? throw new ArgumentNullException(nameof(database));
            Sender = sender ?? throw new ArgumentNullException(nameof(sender));

            Func<RelaySettings> live = () => SettingsManager.Settings;
            Protector = new SecretProtector(Settings.Security.EncryptionKey ?? throw new InvalidOperationException("Security.EncryptionKey is missing."));
            Audit = new AuditService(database, logging);
            Servers = new ServerService(database, Protector, live);
            Devices = new DeviceService(database, Protector, live);
            Notifications = new NotificationService(database, Devices, sender, live, logging);
            Receipts = new ReceiptService(database, sender, live, logging);
            Authentication = new AuthenticationService(database, Servers, live, Audit);
        }

        #endregion
    }
}

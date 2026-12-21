namespace Wink.Server.Classes
{
    using System;
    using SyslogLogging;
    using Wink.Core.Cameras;
    using Wink.Core.Cameras.Devices;
    using Wink.Core.Database;
    using Wink.Core.Notifications;
    using Wink.Core.Security;
    using Wink.Core.Settings;
    using Wink.Server.Services;

    /// <summary>
    /// Services that routes use.
    /// </summary>
    public class ServerContext
    {
        #region Public-Members

        /// <summary>
        /// Settings file.
        /// </summary>
        public SettingsManager SettingsManager { get; }

        /// <summary>
        /// Current settings.
        /// </summary>
        public WinkSettings Settings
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
        /// Encryption.
        /// </summary>
        public SecretProtector Protector { get; }

        /// <summary>
        /// Cameras.
        /// </summary>
        public CameraManager Cameras { get; }

        /// <summary>
        /// Deletes old or unwanted video.
        /// </summary>
        public RetentionService Retention { get; }

        /// <summary>
        /// Timelines and playlists of recorded video.
        /// </summary>
        public PlaybackService Playback { get; }

        /// <summary>
        /// Saves clips.
        /// </summary>
        public ClipService Clips { get; }

        /// <summary>
        /// Signs in to cameras and reads their streams.
        /// </summary>
        public CameraSetup Setup { get; }

        /// <summary>
        /// Finds cameras on the network.
        /// </summary>
        public DiscoveryService Discovery { get; }

        /// <summary>
        /// Reads and changes the cameras themselves: their details, the text on their picture, and their clocks.
        /// </summary>
        public CameraDeviceService Devices { get; }

        /// <summary>
        /// Audit trail.
        /// </summary>
        public AuditService Audit { get; }

        /// <summary>
        /// Sign-in.
        /// </summary>
        public AuthenticationService Authentication { get; }

        /// <summary>
        /// Media links.
        /// </summary>
        public MediaTicketService Tickets { get; }

        /// <summary>
        /// Alerts to phones, ntfy, and webhooks.
        /// </summary>
        public NotificationService Notifications { get; }

        /// <summary>
        /// This server's link to the Wink notification relay.
        /// </summary>
        public RelayConnector Relay { get; }

        /// <summary>
        /// Checks and applies changes to phones and alert channels.
        /// </summary>
        public NotificationEditor NotificationEditor { get; }

        /// <summary>
        /// When the server started.
        /// </summary>
        public DateTime StartedUtc { get; } = DateTime.UtcNow;

        /// <summary>
        /// ffmpeg version, or null when ffmpeg was not found.
        /// </summary>
        public string? FfmpegVersion { get; set; } = null;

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
        /// <param name="describer">Describes pictures, or null for PolyPrompt.</param>
        /// <param name="discovery">Ports and limits for camera discovery. Tests change them.</param>
        public ServerContext(SettingsManager settings, LoggingModule logging, DatabaseDriverBase database, IImageDescriber? describer = null, DiscoveryOptions? discovery = null)
        {
            SettingsManager = settings ?? throw new ArgumentNullException(nameof(settings));
            Logging = logging ?? throw new ArgumentNullException(nameof(logging));
            Database = database ?? throw new ArgumentNullException(nameof(database));

            Func<WinkSettings> live = () => SettingsManager.Settings;
            Protector = new SecretProtector(Settings.Security.EncryptionKey ?? throw new InvalidOperationException("Security.EncryptionKey is missing."));
            Audit = new AuditService(database, logging);
            Authentication = new AuthenticationService(database, Protector, live, Audit);
            Tickets = new MediaTicketService(Protector, Authentication, live);
            Cameras = new CameraManager(database, Protector, live, logging, describer);
            Retention = new RetentionService(database, Cameras.Storage, live, logging, Cameras.Open, Cameras.Low);
            Playback = new PlaybackService(database, Cameras.Storage, Cameras.Open, Cameras.Low);
            Clips = new ClipService(database, Cameras.Storage, Cameras.Inspector, live, logging);
            Setup = new CameraSetup(Protector, live, discovery);
            Discovery = new DiscoveryService(database, Protector, live, logging, Cameras.ApplyAsync, discovery);
            Devices = new CameraDeviceService(database, Protector, live, logging, null, discovery?.WebPort ?? 80);

            NotificationLinks links = new NotificationLinks(live, Tickets.CreateAlertSnapshotPath);
            NotificationSnapshotSource snapshots = new NotificationSnapshotSource(database, Cameras.Storage);
            Notifications = new NotificationService(database, Protector, live, logging, snapshots, links);
            Relay = new RelayConnector(database, Protector, live, logging);
            Notifications.AddSender(new RelayNotificationSender(Relay, database, live, logging));
            NotificationEditor = new NotificationEditor(database, Protector);
            Cameras.Notifications = Notifications;
        }

        #endregion
    }
}

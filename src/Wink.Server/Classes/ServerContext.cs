namespace Wink.Server.Classes
{
    using System;
    using SyslogLogging;
    using Wink.Core.Cameras;
    using Wink.Core.Database;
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
        /// Audit trail.
        /// </summary>
        public AuditService Audit { get; }

        /// <summary>
        /// Sign-in.
        /// </summary>
        public AuthenticationService Authentication { get; }

        /// <summary>
        /// Permissions.
        /// </summary>
        public AuthorizationService Authorization { get; }

        /// <summary>
        /// Media links.
        /// </summary>
        public MediaTicketService Tickets { get; }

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
        public ServerContext(SettingsManager settings, LoggingModule logging, DatabaseDriverBase database, IImageDescriber? describer = null)
        {
            SettingsManager = settings ?? throw new ArgumentNullException(nameof(settings));
            Logging = logging ?? throw new ArgumentNullException(nameof(logging));
            Database = database ?? throw new ArgumentNullException(nameof(database));

            Func<WinkSettings> live = () => SettingsManager.Settings;
            Protector = new SecretProtector(Settings.Security.EncryptionKey ?? throw new InvalidOperationException("Security.EncryptionKey is missing."));
            Audit = new AuditService(database, logging);
            Authentication = new AuthenticationService(database, Protector, live, Audit);
            Authorization = new AuthorizationService(database);
            Tickets = new MediaTicketService(Protector, Authentication, Authorization, live);
            Cameras = new CameraManager(database, Protector, live, logging, describer);
        }

        #endregion
    }
}

namespace Wink.Core.Settings
{
    using System;
    using Wink.Core.Database;

    /// <summary>
    /// Every server setting.
    /// </summary>
    public class WinkSettings
    {
        #region Public-Members

        /// <summary>
        /// When the settings file was created.
        /// </summary>
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// REST listener.
        /// </summary>
        public RestSettings Rest
        {
            get
            {
                return _Rest;
            }
            set
            {
                _Rest = value ?? new RestSettings();
            }
        }

        /// <summary>
        /// Database.
        /// </summary>
        public DatabaseSettings Database
        {
            get
            {
                return _Database;
            }
            set
            {
                _Database = value ?? new DatabaseSettings();
            }
        }

        /// <summary>
        /// Sign-in, sessions, and encryption.
        /// </summary>
        public SecuritySettings Security
        {
            get
            {
                return _Security;
            }
            set
            {
                _Security = value ?? new SecuritySettings();
            }
        }

        /// <summary>
        /// Storage and media tools.
        /// </summary>
        public MediaSettings Media
        {
            get
            {
                return _Media;
            }
            set
            {
                _Media = value ?? new MediaSettings();
            }
        }

        /// <summary>
        /// Recording.
        /// </summary>
        public RecordingSettings Recording
        {
            get
            {
                return _Recording;
            }
            set
            {
                _Recording = value ?? new RecordingSettings();
            }
        }

        /// <summary>
        /// Saved clips.
        /// </summary>
        public ClipSettings Clips
        {
            get
            {
                return _Clips;
            }
            set
            {
                _Clips = value ?? new ClipSettings();
            }
        }

        /// <summary>
        /// Motion detection.
        /// </summary>
        public MotionSettings Motion
        {
            get
            {
                return _Motion;
            }
            set
            {
                _Motion = value ?? new MotionSettings();
            }
        }

        /// <summary>
        /// Live view.
        /// </summary>
        public LiveViewSettings LiveView
        {
            get
            {
                return _LiveView;
            }
            set
            {
                _LiveView = value ?? new LiveViewSettings();
            }
        }

        /// <summary>
        /// Camera discovery.
        /// </summary>
        public DiscoverySettings Discovery
        {
            get
            {
                return _Discovery;
            }
            set
            {
                _Discovery = value ?? new DiscoverySettings();
            }
        }

        /// <summary>
        /// Settings applied to the cameras themselves.
        /// </summary>
        public CameraSettings Cameras
        {
            get
            {
                return _Cameras;
            }
            set
            {
                _Cameras = value ?? new CameraSettings();
            }
        }

        /// <summary>
        /// AI descriptions.
        /// </summary>
        public AnalysisSettings Analysis
        {
            get
            {
                return _Analysis;
            }
            set
            {
                _Analysis = value ?? new AnalysisSettings();
            }
        }

        /// <summary>
        /// Alerts to phones, ntfy, and webhooks.
        /// </summary>
        public NotificationSettings Notifications
        {
            get
            {
                return _Notifications;
            }
            set
            {
                _Notifications = value ?? new NotificationSettings();
            }
        }

        /// <summary>
        /// Request history.
        /// </summary>
        public RequestHistorySettings RequestHistory
        {
            get
            {
                return _RequestHistory;
            }
            set
            {
                _RequestHistory = value ?? new RequestHistorySettings();
            }
        }

        /// <summary>
        /// Logging.
        /// </summary>
        public LoggingSettings Logging
        {
            get
            {
                return _Logging;
            }
            set
            {
                _Logging = value ?? new LoggingSettings();
            }
        }

        /// <summary>
        /// Telemetry.
        /// </summary>
        public TelemetrySettings Telemetry
        {
            get
            {
                return _Telemetry;
            }
            set
            {
                _Telemetry = value ?? new TelemetrySettings();
            }
        }

        #endregion

        #region Private-Members

        private RestSettings _Rest = new RestSettings();
        private DatabaseSettings _Database = new DatabaseSettings();
        private SecuritySettings _Security = new SecuritySettings();
        private MediaSettings _Media = new MediaSettings();
        private RecordingSettings _Recording = new RecordingSettings();
        private ClipSettings _Clips = new ClipSettings();
        private MotionSettings _Motion = new MotionSettings();
        private LiveViewSettings _LiveView = new LiveViewSettings();
        private DiscoverySettings _Discovery = new DiscoverySettings();
        private CameraSettings _Cameras = new CameraSettings();
        private AnalysisSettings _Analysis = new AnalysisSettings();
        private NotificationSettings _Notifications = new NotificationSettings();
        private RequestHistorySettings _RequestHistory = new RequestHistorySettings();
        private LoggingSettings _Logging = new LoggingSettings();
        private TelemetrySettings _Telemetry = new TelemetrySettings();

        #endregion
    }
}

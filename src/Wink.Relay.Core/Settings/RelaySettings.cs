namespace Wink.Relay.Core.Settings
{
    /// <summary>
    /// Every relay setting, as stored in relay.json.
    /// </summary>
    public class RelaySettings
    {
        #region Public-Members

        /// <summary>
        /// REST listener. Changes need a restart.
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
        /// Database. Changes need a restart.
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
        /// Keys and authentication limits.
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
        /// Expo's push service.
        /// </summary>
        public ExpoSettings Expo
        {
            get
            {
                return _Expo;
            }
            set
            {
                _Expo = value ?? new ExpoSettings();
            }
        }

        /// <summary>
        /// Rate and size limits.
        /// </summary>
        public LimitSettings Limits
        {
            get
            {
                return _Limits;
            }
            set
            {
                _Limits = value ?? new LimitSettings();
            }
        }

        /// <summary>
        /// How long records are kept.
        /// </summary>
        public RetentionSettings Retention
        {
            get
            {
                return _Retention;
            }
            set
            {
                _Retention = value ?? new RetentionSettings();
            }
        }

        /// <summary>
        /// Request capture. Off by default, because captured bodies would hold push tokens and alert text.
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
        /// Logging. Changes need a restart.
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
        /// Telemetry export. Changes need a restart.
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
        private ExpoSettings _Expo = new ExpoSettings();
        private LimitSettings _Limits = new LimitSettings();
        private RetentionSettings _Retention = new RetentionSettings();
        private RequestHistorySettings _RequestHistory = new RequestHistorySettings();
        private LoggingSettings _Logging = new LoggingSettings();
        private TelemetrySettings _Telemetry = new TelemetrySettings();

        #endregion
    }
}

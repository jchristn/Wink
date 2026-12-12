namespace Wink.Core.Settings
{
    using System;

    /// <summary>
    /// Sign-in, session, and encryption settings.
    /// </summary>
    public class SecuritySettings
    {
        #region Public-Members

        /// <summary>
        /// Key that protects camera passwords, session tokens, and media links: 32 random bytes in base64. Generated on first boot. Losing it makes stored camera passwords unreadable.
        /// </summary>
        public string? EncryptionKey { get; set; } = null;

        /// <summary>
        /// Minutes a session lasts, 5 to 43200. Default 1440.
        /// </summary>
        public int SessionLifetimeMinutes
        {
            get
            {
                return _SessionLifetimeMinutes;
            }
            set
            {
                _SessionLifetimeMinutes = Math.Clamp(value, 5, 43200);
            }
        }

        /// <summary>
        /// Minutes a link to a snapshot, recording, or live stream works, 1 to 1440. Default 240.
        /// </summary>
        public int MediaLinkLifetimeMinutes
        {
            get
            {
                return _MediaLinkLifetimeMinutes;
            }
            set
            {
                _MediaLinkLifetimeMinutes = Math.Clamp(value, 1, 1440);
            }
        }

        /// <summary>
        /// Failed sign-ins allowed per address per minute, 3 to 1000. Default 10.
        /// </summary>
        public int MaxFailedSignInsPerMinute
        {
            get
            {
                return _MaxFailedSignInsPerMinute;
            }
            set
            {
                _MaxFailedSignInsPerMinute = Math.Clamp(value, 3, 1000);
            }
        }

        /// <summary>
        /// Days to keep audit records, 1 to 3650. Default 365.
        /// </summary>
        public int AuditRetentionDays
        {
            get
            {
                return _AuditRetentionDays;
            }
            set
            {
                _AuditRetentionDays = Math.Clamp(value, 1, 3650);
            }
        }

        #endregion

        #region Private-Members

        private int _SessionLifetimeMinutes = 1440;
        private int _MediaLinkLifetimeMinutes = 240;
        private int _MaxFailedSignInsPerMinute = 10;
        private int _AuditRetentionDays = 365;

        #endregion
    }
}

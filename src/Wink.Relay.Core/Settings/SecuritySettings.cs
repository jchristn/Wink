namespace Wink.Relay.Core.Settings
{
    using System;

    /// <summary>
    /// Keys and authentication limits.
    /// </summary>
    public class SecuritySettings
    {
        #region Public-Members

        /// <summary>
        /// Key that encrypts push tokens and server secrets at rest: 32 random bytes in base64. Created on the first start when
        /// missing. The environment variable WINK_RELAY_ENCRYPTION_KEY overrides it. Never returned by the settings API.
        /// Changing it makes every stored token and server secret unreadable.
        /// </summary>
        public string? EncryptionKey { get; set; } = null;

        /// <summary>
        /// Publisher key for the admin routes, sent as x-api-key. Null or empty turns the admin routes off. The environment
        /// variable WINK_RELAY_ADMIN_KEY overrides it. Never returned by the settings API.
        /// </summary>
        public string? AdminKey { get; set; } = null;

        /// <summary>
        /// Largest difference, in seconds, between x-date on a signed request and the relay's clock. Nonces are remembered for
        /// the same time. Default 300. Minimum 30, maximum 900.
        /// </summary>
        public int ClockSkewSeconds
        {
            get
            {
                return _ClockSkewSeconds;
            }
            set
            {
                _ClockSkewSeconds = Math.Clamp(value, 30, 900);
            }
        }

        /// <summary>
        /// Seconds that the previous secret of a server keeps working after a rotation, so that a server can switch without
        /// dropping alerts. Default 300. Minimum 0 (the old secret stops at once), maximum 86400.
        /// </summary>
        public int RotationGraceSeconds
        {
            get
            {
                return _RotationGraceSeconds;
            }
            set
            {
                _RotationGraceSeconds = Math.Clamp(value, 0, 86400);
            }
        }

        /// <summary>
        /// Failed signatures per access key in one minute before the key is locked out. Default 20. Minimum 1, maximum 1000.
        /// </summary>
        public int MaxBadSignaturesPerMinute
        {
            get
            {
                return _MaxBadSignaturesPerMinute;
            }
            set
            {
                _MaxBadSignaturesPerMinute = Math.Clamp(value, 1, 1000);
            }
        }

        /// <summary>
        /// Minutes an access key stays locked out (every request answers 429) after too many failed signatures. Default 10.
        /// Minimum 1, maximum 1440.
        /// </summary>
        public int LockoutMinutes
        {
            get
            {
                return _LockoutMinutes;
            }
            set
            {
                _LockoutMinutes = Math.Clamp(value, 1, 1440);
            }
        }

        #endregion

        #region Private-Members

        private int _ClockSkewSeconds = 300;
        private int _RotationGraceSeconds = 300;
        private int _MaxBadSignaturesPerMinute = 20;
        private int _LockoutMinutes = 10;

        #endregion
    }
}

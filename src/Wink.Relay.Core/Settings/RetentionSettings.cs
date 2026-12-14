namespace Wink.Relay.Core.Settings
{
    using System;

    /// <summary>
    /// How long records are kept. Changes apply live.
    /// </summary>
    public class RetentionSettings
    {
        #region Public-Members

        /// <summary>
        /// Days to keep push records (outcomes only, never alert text). Default 7. Minimum 1, maximum 365.
        /// </summary>
        public int PushRetentionDays
        {
            get
            {
                return _PushRetentionDays;
            }
            set
            {
                _PushRetentionDays = Math.Clamp(value, 1, 365);
            }
        }

        /// <summary>
        /// Days to keep audit records. Default 90. Minimum 1, maximum 3650.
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

        private int _PushRetentionDays = 7;
        private int _AuditRetentionDays = 90;

        #endregion
    }
}

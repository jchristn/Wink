namespace Wink.Relay.Core.Settings
{
    using System;

    /// <summary>
    /// Database settings. The relay uses SQLite only. Changes require a restart.
    /// </summary>
    public class DatabaseSettings
    {
        #region Public-Members

        /// <summary>
        /// SQLite database filename. Default "data/relay.db".
        /// </summary>
        /// <exception cref="ArgumentNullException">Thrown when set to null or whitespace.</exception>
        public string Filename
        {
            get
            {
                return _Filename;
            }
            set
            {
                if (String.IsNullOrWhiteSpace(value)) throw new ArgumentNullException(nameof(Filename));
                _Filename = value;
            }
        }

        /// <summary>
        /// Command timeout in seconds. Default 30. Minimum 1, maximum 3600.
        /// </summary>
        public int CommandTimeoutSeconds
        {
            get
            {
                return _CommandTimeoutSeconds;
            }
            set
            {
                _CommandTimeoutSeconds = Math.Clamp(value, 1, 3600);
            }
        }

        #endregion

        #region Private-Members

        private string _Filename = "data/relay.db";
        private int _CommandTimeoutSeconds = 30;

        #endregion
    }
}

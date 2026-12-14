namespace Wink.Relay.Core.Services
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// One message for Expo's push service. Lives only in memory for the length of a request.
    /// </summary>
    public class PushMessage
    {
        #region Public-Members

        /// <summary>
        /// Expo push token.
        /// </summary>
        public string To { get; set; } = String.Empty;

        /// <summary>
        /// Title.
        /// </summary>
        public string Title { get; set; } = String.Empty;

        /// <summary>
        /// Body, or null.
        /// </summary>
        public string? Body { get; set; } = null;

        /// <summary>
        /// Data for the app. Null values are left out. Never null.
        /// </summary>
        public Dictionary<string, string?> Data
        {
            get
            {
                return _Data;
            }
            set
            {
                _Data = value ?? new Dictionary<string, string?>();
            }
        }

        /// <summary>
        /// Seconds Apple and Google keep trying. 0 to 3600.
        /// </summary>
        public int TimeToLiveSeconds { get; set; } = 600;

        /// <summary>
        /// Android notification channel. Default "motion".
        /// </summary>
        public string ChannelId { get; set; } = "motion";

        #endregion

        #region Private-Members

        private Dictionary<string, string?> _Data = new Dictionary<string, string?>(StringComparer.Ordinal);

        #endregion
    }
}

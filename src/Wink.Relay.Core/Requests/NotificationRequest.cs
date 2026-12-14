namespace Wink.Relay.Core.Requests
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Body of POST /v1.0/notifications: one alert for up to Limits.MaxBatch devices. The title and body pass through to
    /// Expo and are never stored or logged.
    /// </summary>
    public class NotificationRequest
    {
        #region Public-Members

        /// <summary>
        /// Devices to alert, 1 to Limits.MaxBatch (default 50). Duplicates are sent once. Never null.
        /// </summary>
        public List<string> DeviceIds
        {
            get
            {
                return _DeviceIds;
            }
            set
            {
                _DeviceIds = value ?? new List<string>();
            }
        }

        /// <summary>
        /// Title, 1 to 64 characters.
        /// </summary>
        public string Title { get; set; } = String.Empty;

        /// <summary>
        /// Body, 0 to 178 characters.
        /// </summary>
        public string? Body { get; set; } = null;

        /// <summary>
        /// Identifiers for the app.
        /// </summary>
        public NotificationData Data
        {
            get
            {
                return _Data;
            }
            set
            {
                _Data = value ?? new NotificationData();
            }
        }

        /// <summary>
        /// Seconds Apple and Google keep trying to deliver the alert to a phone that is off. 0 to 3600. Default 600.
        /// </summary>
        public int TimeToLiveSeconds { get; set; } = 600;

        #endregion

        #region Private-Members

        private List<string> _DeviceIds = new List<string>();
        private NotificationData _Data = new NotificationData();

        #endregion
    }
}

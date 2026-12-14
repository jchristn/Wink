namespace Wink.Relay.Sdk
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Body of POST /v1.0/notifications. The relay passes the title and body to Expo and never stores them.
    /// </summary>
    public class NotificationRequest
    {
        #region Public-Members

        /// <summary>
        /// Devices to alert, 1 to 50. Never null.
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
        /// Body, at most 178 characters, or null.
        /// </summary>
        public string? Body { get; set; } = null;

        /// <summary>
        /// Data for the app. Never null.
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
        /// Seconds Apple and Google keep trying to deliver, 0 to 3600.
        /// </summary>
        public int TimeToLiveSeconds { get; set; } = 600;

        #endregion

        #region Private-Members

        private List<string> _DeviceIds = new List<string>();
        private NotificationData _Data = new NotificationData();

        #endregion
    }
}

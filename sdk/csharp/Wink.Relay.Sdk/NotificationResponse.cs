namespace Wink.Relay.Sdk
{
    using System.Collections.Generic;

    /// <summary>
    /// Answer to POST /v1.0/notifications.
    /// </summary>
    public class NotificationResponse
    {
        #region Public-Members

        /// <summary>
        /// One result per distinct device, in the order sent. Never null.
        /// </summary>
        public List<NotificationResult> Results
        {
            get
            {
                return _Results;
            }
            set
            {
                _Results = value ?? new List<NotificationResult>();
            }
        }

        /// <summary>
        /// Devices whose push Expo took.
        /// </summary>
        public int AcceptedCount { get; set; } = 0;

        #endregion

        #region Private-Members

        private List<NotificationResult> _Results = new List<NotificationResult>();

        #endregion
    }
}

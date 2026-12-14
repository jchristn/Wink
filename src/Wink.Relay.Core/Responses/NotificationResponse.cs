namespace Wink.Relay.Core.Responses
{
    using System.Collections.Generic;

    /// <summary>
    /// Answer to POST /v1.0/notifications: one result per device, in the order sent. A bounded batch, not a list.
    /// </summary>
    public class NotificationResponse
    {
        #region Public-Members

        /// <summary>
        /// One result per distinct device. Never null.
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
        /// Results that are Accepted.
        /// </summary>
        public int AcceptedCount { get; set; } = 0;

        #endregion

        #region Private-Members

        private List<NotificationResult> _Results = new List<NotificationResult>();

        #endregion
    }
}

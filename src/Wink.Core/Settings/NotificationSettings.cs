namespace Wink.Core.Settings
{
    using System;

    /// <summary>
    /// Alerts: to the Wink app through the relay, to ntfy, and to webhooks. Every value applies at once.
    /// </summary>
    public class NotificationSettings
    {
        #region Public-Members

        /// <summary>
        /// True to send alerts. Default true. When false, nothing is sent and nothing is recorded.
        /// </summary>
        public bool Enable { get; set; } = true;

        /// <summary>
        /// Seconds between two alerts of the same kind for the same camera, 0 to 3600. Default 120. 0 sends every event.
        /// </summary>
        public int CooldownSeconds
        {
            get
            {
                return _CooldownSeconds;
            }
            set
            {
                _CooldownSeconds = Math.Clamp(value, 0, 3600);
            }
        }

        /// <summary>
        /// True to put the camera name in alerts, such as "Motion at Driveway". False for a generic "Motion detected", for
        /// households that do not want names to pass through Apple, Google, and the relay. Default true.
        /// </summary>
        public bool IncludeCameraNames { get; set; } = true;

        /// <summary>
        /// Milliseconds to wait for one attempt to send, 1000 to 60000. Default 10000.
        /// </summary>
        public int SendTimeoutMs
        {
            get
            {
                return _SendTimeoutMs;
            }
            set
            {
                _SendTimeoutMs = Math.Clamp(value, 1000, 60000);
            }
        }

        /// <summary>
        /// Attempts for an alert that fails for a reason that may pass, 1 to 5. Default 3. Waits 2 and then 8 seconds between attempts.
        /// </summary>
        public int MaxAttempts
        {
            get
            {
                return _MaxAttempts;
            }
            set
            {
                _MaxAttempts = Math.Clamp(value, 1, 5);
            }
        }

        /// <summary>
        /// Seconds an ntfy alert waits for the event's picture before it is sent without it, 0 to 30. Default 5.
        /// </summary>
        public int SnapshotWaitSeconds
        {
            get
            {
                return _SnapshotWaitSeconds;
            }
            set
            {
                _SnapshotWaitSeconds = Math.Clamp(value, 0, 30);
            }
        }

        /// <summary>
        /// Minutes the picture link in a webhook works, 5 to 1440. Default 60.
        /// </summary>
        public int WebhookLinkMinutes
        {
            get
            {
                return _WebhookLinkMinutes;
            }
            set
            {
                _WebhookLinkMinutes = Math.Clamp(value, 5, 1440);
            }
        }

        /// <summary>
        /// Days the list of alerts sent is kept, 1 to 365. Default 30.
        /// </summary>
        public int DeliveryRetentionDays
        {
            get
            {
                return _DeliveryRetentionDays;
            }
            set
            {
                _DeliveryRetentionDays = Math.Clamp(value, 1, 365);
            }
        }

        /// <summary>
        /// Address at which people open the dashboard, such as https://wink.example.com. Used for links in ntfy and webhook
        /// alerts. Null: alerts have no links. Must be http or https.
        /// </summary>
        public string? PublicUrl
        {
            get
            {
                return _PublicUrl;
            }
            set
            {
                _PublicUrl = String.IsNullOrWhiteSpace(value) ? null : value.Trim().TrimEnd('/');
            }
        }

        /// <summary>
        /// The Wink relay.
        /// </summary>
        public NotificationRelaySettings Relay
        {
            get
            {
                return _Relay;
            }
            set
            {
                _Relay = value ?? new NotificationRelaySettings();
            }
        }

        #endregion

        #region Private-Members

        private int _CooldownSeconds = 120;
        private int _SendTimeoutMs = 10000;
        private int _MaxAttempts = 3;
        private int _SnapshotWaitSeconds = 5;
        private int _WebhookLinkMinutes = 60;
        private int _DeliveryRetentionDays = 30;
        private string? _PublicUrl = null;
        private NotificationRelaySettings _Relay = new NotificationRelaySettings();

        #endregion
    }
}

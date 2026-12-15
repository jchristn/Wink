namespace Wink.Core.Models
{
    using System;
    using System.Text.Json.Serialization;
    using Wink.Core.Enums;
    using Wink.Core.Helpers;

    /// <summary>
    /// An ntfy topic or a webhook: a way to get alerts that does not use the relay. The secret is never returned.
    /// </summary>
    public class NotificationChannel
    {
        #region Public-Members

        /// <summary>
        /// Record identifier, starting with nch_.
        /// </summary>
        public string Id
        {
            get
            {
                return _Id;
            }
            set
            {
                if (String.IsNullOrWhiteSpace(value)) throw new ArgumentNullException(nameof(Id));
                _Id = value;
            }
        }

        /// <summary>
        /// Name, at most 128 characters.
        /// </summary>
        public string Name
        {
            get
            {
                return _Name;
            }
            set
            {
                if (String.IsNullOrWhiteSpace(value)) throw new ArgumentNullException(nameof(Name));
                _Name = value.Trim();
            }
        }

        /// <summary>
        /// ntfy or webhook.
        /// </summary>
        public NotificationChannelTypeEnum Type { get; set; } = NotificationChannelTypeEnum.Ntfy;

        /// <summary>
        /// ntfy: the server, such as https://ntfy.sh. Webhook: the URL that gets the POST.
        /// </summary>
        public string Url { get; set; } = String.Empty;

        /// <summary>
        /// ntfy only: the topic.
        /// </summary>
        public string? Topic { get; set; } = null;

        /// <summary>
        /// ntfy: an access token. Webhook: the signing secret. Encrypted, never returned.
        /// </summary>
        [JsonIgnore]
        public string? SecretEncrypted { get; set; } = null;

        /// <summary>
        /// Whether a secret is stored.
        /// </summary>
        public bool SecretSet
        {
            get
            {
                return !String.IsNullOrEmpty(SecretEncrypted);
            }
        }

        /// <summary>
        /// The last four characters of the secret.
        /// </summary>
        public string? SecretLastFour { get; set; } = null;

        /// <summary>
        /// True: every camera, including ones added later. False: only the cameras in its camera list.
        /// </summary>
        public bool AllCameras { get; set; } = true;

        /// <summary>
        /// Number of chosen cameras when AllCameras is false. Not stored.
        /// </summary>
        public int CameraCount { get; set; } = 0;

        /// <summary>
        /// Whether motion sends an alert.
        /// </summary>
        public bool MotionAlerts { get; set; } = true;

        /// <summary>
        /// Whether a camera going offline or coming back sends an alert.
        /// </summary>
        public bool OfflineAlerts { get; set; } = true;

        /// <summary>
        /// ntfy only: attach the event's picture when it is ready within Notifications.SnapshotWaitSeconds.
        /// </summary>
        public bool AttachSnapshot { get; set; } = false;

        /// <summary>
        /// Whether it gets alerts.
        /// </summary>
        public bool Active { get; set; } = true;

        /// <summary>
        /// When an alert last reached it.
        /// </summary>
        public DateTime? LastDeliveredUtc { get; set; } = null;

        /// <summary>
        /// When an alert last failed.
        /// </summary>
        public DateTime? LastFailureUtc { get; set; } = null;

        /// <summary>
        /// Why the last alert failed.
        /// </summary>
        public string? LastFailure { get; set; } = null;

        /// <summary>
        /// Why the last alert failed, for apps to show in the person's language. LastFailure is the English detail.
        /// </summary>
        public NotificationReasonEnum? LastFailureReason { get; set; } = null;

        /// <summary>
        /// Creation time.
        /// </summary>
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Time of the last change.
        /// </summary>
        public DateTime LastUpdateUtc { get; set; } = DateTime.UtcNow;

        #endregion

        #region Private-Members

        private string _Id = IdGenerator.Generate(Constants.NotificationChannelPrefix);
        private string _Name = "Channel";

        #endregion
    }
}

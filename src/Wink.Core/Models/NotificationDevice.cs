namespace Wink.Core.Models
{
    using System;
    using System.Text.Json.Serialization;
    using Wink.Core.Enums;
    using Wink.Core.Helpers;

    /// <summary>
    /// A phone that gets alerts. It belongs to the person who signed in on it, not to one session.
    /// The push token itself is never returned, only its last four characters.
    /// </summary>
    public class NotificationDevice
    {
        #region Public-Members

        /// <summary>
        /// Record identifier, starting with ntd_.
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
        /// The user who signed in on the phone.
        /// </summary>
        public string UserId { get; set; } = String.Empty;

        /// <summary>
        /// The person's name or email, for the Phones list. Not stored.
        /// </summary>
        public string? UserName { get; set; } = null;

        /// <summary>
        /// Name of the phone, at most 128 characters.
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
        /// Kind of phone.
        /// </summary>
        public NotificationPlatformEnum Platform { get; set; } = NotificationPlatformEnum.Ios;

        /// <summary>
        /// The Expo push token, encrypted. Never returned.
        /// </summary>
        [JsonIgnore]
        public string? PushTokenEncrypted { get; set; } = null;

        /// <summary>
        /// SHA-256 of the push token in hexadecimal, unique, used to find the phone when it registers again. Never returned.
        /// </summary>
        [JsonIgnore]
        public string PushTokenHash { get; set; } = String.Empty;

        /// <summary>
        /// The last four characters of the push token.
        /// </summary>
        public string? TokenLastFour { get; set; } = null;

        /// <summary>
        /// Version of the Wink app.
        /// </summary>
        public string? AppVersion { get; set; } = null;

        /// <summary>
        /// The app's language, such as en or pt. Alerts are written in it.
        /// </summary>
        public string? Locale { get; set; } = null;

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
        /// Start of quiet hours in minutes after midnight in the household time zone, 0 to 1439. Null with QuietEndMinute for none.
        /// </summary>
        public int? QuietStartMinute { get; set; } = null;

        /// <summary>
        /// End of quiet hours in minutes after midnight in the household time zone, 0 to 1439. A start after the end wraps midnight.
        /// </summary>
        public int? QuietEndMinute { get; set; } = null;

        /// <summary>
        /// No alerts until this time.
        /// </summary>
        public DateTime? PausedUntilUtc { get; set; } = null;

        /// <summary>
        /// This phone's identifier at the relay, or null when the relay does not know it. Never returned.
        /// </summary>
        [JsonIgnore]
        public string? RelayDeviceId { get; set; } = null;

        /// <summary>
        /// True when the relay knows this phone.
        /// </summary>
        public bool RelayRegistered
        {
            get
            {
                return !String.IsNullOrEmpty(RelayDeviceId);
            }
        }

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
        /// Whether it gets alerts.
        /// </summary>
        public bool Active { get; set; } = true;

        /// <summary>
        /// Why it no longer gets alerts, when Active is false.
        /// </summary>
        public NotificationInactiveReasonEnum? InactiveReason { get; set; } = null;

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

        private string _Id = IdGenerator.Generate(Constants.NotificationDevicePrefix);
        private string _Name = "Phone";

        #endregion
    }
}

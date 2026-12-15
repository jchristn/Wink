namespace Wink.Core.Requests
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json.Serialization;

    /// <summary>
    /// Changes to a phone that gets alerts.
    /// </summary>
    public class NotificationDeviceUpdateRequest
    {
        #region Public-Members

        /// <summary>
        /// Name of the phone, at most 128 characters.
        /// </summary>
        public string Name { get; set; } = String.Empty;

        /// <summary>
        /// True: every camera, including ones added later. False: only the cameras in CameraIds.
        /// </summary>
        public bool AllCameras { get; set; } = true;

        /// <summary>
        /// The chosen cameras when AllCameras is false: at least 1 and at most 1000, and required then. When AllCameras is
        /// true, left out or null keeps the current list.
        /// </summary>
        public List<string>? CameraIds { get; set; } = null;

        /// <summary>
        /// Whether motion sends an alert.
        /// </summary>
        public bool MotionAlerts { get; set; } = true;

        /// <summary>
        /// Whether a camera going offline or coming back sends an alert.
        /// </summary>
        public bool OfflineAlerts { get; set; } = true;

        /// <summary>
        /// Start of quiet hours in minutes after midnight, 0 to 1439. Set both or neither.
        /// </summary>
        public int? QuietStartMinute { get; set; } = null;

        /// <summary>
        /// End of quiet hours in minutes after midnight, 0 to 1439. A start after the end wraps midnight.
        /// </summary>
        public int? QuietEndMinute { get; set; } = null;

        /// <summary>
        /// No alerts until this time. Null: not paused.
        /// </summary>
        public DateTime? PausedUntilUtc { get; set; } = null;

        /// <summary>
        /// The app's language. Left out: keep.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Locale
        {
            get
            {
                return _Locale;
            }
            set
            {
                _Locale = value;
                LocaleProvided = true;
            }
        }

        /// <summary>
        /// Whether Locale was in the request.
        /// </summary>
        [JsonIgnore]
        public bool LocaleProvided { get; private set; } = false;

        #endregion

        #region Private-Members

        private string? _Locale = null;

        #endregion
    }
}

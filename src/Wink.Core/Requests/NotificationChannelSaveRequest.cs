namespace Wink.Core.Requests
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json.Serialization;
    using Wink.Core.Enums;

    /// <summary>
    /// A new alert channel, or changes to one.
    /// </summary>
    public class NotificationChannelSaveRequest
    {
        #region Public-Members

        /// <summary>
        /// Name, at most 128 characters.
        /// </summary>
        public string Name { get; set; } = String.Empty;

        /// <summary>
        /// ntfy or webhook.
        /// </summary>
        public NotificationChannelTypeEnum Type { get; set; } = NotificationChannelTypeEnum.Ntfy;

        /// <summary>
        /// ntfy: the server, such as https://ntfy.sh. Webhook: the URL that gets the POST. http or https, at most 2048 characters.
        /// </summary>
        public string Url { get; set; } = String.Empty;

        /// <summary>
        /// ntfy only: the topic, 1 to 64 letters, digits, hyphens, and underscores.
        /// </summary>
        public string? Topic { get; set; } = null;

        /// <summary>
        /// ntfy: an access token. Webhook: the signing secret. Left out: keep. Null: remove. Text: replace. At most 1024 characters.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Secret
        {
            get
            {
                return _Secret;
            }
            set
            {
                _Secret = value;
                SecretProvided = true;
            }
        }

        /// <summary>
        /// Whether Secret was in the request.
        /// </summary>
        [JsonIgnore]
        public bool SecretProvided { get; private set; } = false;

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
        /// ntfy only: attach the event's picture when it is ready within a few seconds.
        /// </summary>
        public bool AttachSnapshot { get; set; } = false;

        /// <summary>
        /// Whether it gets alerts.
        /// </summary>
        public bool Active { get; set; } = true;

        #endregion

        #region Private-Members

        private string? _Secret = null;

        #endregion
    }
}

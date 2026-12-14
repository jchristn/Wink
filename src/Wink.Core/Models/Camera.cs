namespace Wink.Core.Models
{
    using System;
    using System.Text.Json.Serialization;
    using Wink.Core.Cameras;
    using Wink.Core.Enums;
    using Wink.Core.Helpers;

    /// <summary>
    /// A network camera.
    /// </summary>
    public class Camera
    {
        #region Public-Members

        /// <summary>
        /// Record identifier.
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
        /// Display name.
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
        /// Where the camera is, for example "Driveway".
        /// </summary>
        public string? Location { get; set; } = null;

        /// <summary>
        /// Manufacturer.
        /// </summary>
        public string? Manufacturer { get; set; } = null;

        /// <summary>
        /// Model.
        /// </summary>
        public string? Model { get; set; } = null;

        /// <summary>
        /// Firmware version the camera reports.
        /// </summary>
        public string? FirmwareVersion { get; set; } = null;

        /// <summary>
        /// Serial number the camera reports.
        /// </summary>
        public string? SerialNumber { get; set; } = null;

        /// <summary>
        /// Hostname or IP address.
        /// </summary>
        public string? Hostname { get; set; } = null;

        /// <summary>
        /// New address, when discovery sees this camera somewhere else. Null otherwise.
        /// </summary>
        public string? DetectedHostname { get; set; } = null;

        /// <summary>
        /// Permanent identifier the camera announces, used to recognise it after its address changes.
        /// </summary>
        public string? EndpointId { get; set; } = null;

        /// <summary>
        /// ONVIF port, 1 to 65535.
        /// </summary>
        public int OnvifPort
        {
            get
            {
                return _OnvifPort;
            }
            set
            {
                _OnvifPort = Math.Clamp(value, 1, 65535);
            }
        }

        /// <summary>
        /// User name for the camera.
        /// </summary>
        public string? Username { get; set; } = null;

        /// <summary>
        /// Encrypted camera password. Never serialized.
        /// </summary>
        [JsonIgnore]
        public string? PasswordEncrypted { get; set; } = null;

        /// <summary>
        /// Full-quality stream (rtsp, rtsps, http, or https), without credentials. Used for recording.
        /// </summary>
        public string? MainStreamUrl { get; set; } = null;

        /// <summary>
        /// Low-resolution stream, without credentials. Used for motion detection and live view when set.
        /// </summary>
        public string? SubStreamUrl { get; set; } = null;

        /// <summary>
        /// Off, Continuous, or Motion.
        /// </summary>
        public RecordingModeEnum RecordingMode { get; set; } = RecordingModeEnum.Continuous;

        /// <summary>
        /// True to record audio.
        /// </summary>
        public bool AudioEnabled { get; set; } = false;

        /// <summary>
        /// True to detect motion.
        /// </summary>
        public bool MotionEnabled { get; set; } = true;

        /// <summary>
        /// Motion sensitivity, 1 (least) to 100 (most). Default 50. A frame counts as motion when 25% of the watched part of
        /// the picture changes at 1, 5% at 50, and 0.5% at 100, and an event starts when motion lasts about a second.
        /// </summary>
        public int MotionSensitivity
        {
            get
            {
                return _MotionSensitivity;
            }
            set
            {
                _MotionSensitivity = Math.Clamp(value, 1, 100);
            }
        }

        /// <summary>
        /// Parts of the picture that motion detection watches, or null for the whole picture. ZoneCells (144) characters, one
        /// per cell of a grid of 16 columns and 9 rows, row by row from the top left: '1' for a watched cell and '0' for an
        /// ignored one. Motion is the share of the watched part that changed, so a smaller area makes movement in it count
        /// for more. A text of only '1' is stored as null.
        /// </summary>
        public string? MotionZones
        {
            get
            {
                return _MotionZones;
            }
            set
            {
                _MotionZones = String.IsNullOrEmpty(value) || (MotionDetector.IsValidZones(value) && value.IndexOf('0') < 0) ? null : value;
            }
        }

        /// <summary>
        /// Hours to keep video without motion, 0 to 87600, or null to keep all video for the full retention
        /// (Recording.RetentionHours). Older segments with no motion event within Recording.MotionPaddingSeconds of them are
        /// deleted, and segments with motion stay for the full retention. 0 keeps only video with motion. Applies only to
        /// video that was recorded while motion detection ran. Default null.
        /// </summary>
        public int? StillRetentionHours
        {
            get
            {
                return _StillRetentionHours;
            }
            set
            {
                _StillRetentionHours = value == null ? null : Math.Clamp(value.Value, 0, 87600);
            }
        }

        /// <summary>
        /// True to describe motion events with the configured AI model.
        /// </summary>
        public bool AnalysisEnabled { get; set; } = false;

        /// <summary>
        /// Last known connection status. Set by the server.
        /// </summary>
        public CameraStatusEnum Status { get; set; } = CameraStatusEnum.Unknown;

        /// <summary>
        /// Detail for the status. Set by the server.
        /// </summary>
        public string? StatusMessage { get; set; } = null;

        /// <summary>
        /// When video was last received. Set by the server.
        /// </summary>
        public DateTime? LastSeenUtc { get; set; } = null;

        /// <summary>
        /// True for a camera that discovery added and nobody has saved yet.
        /// </summary>
        public bool IsNew { get; set; } = false;

        /// <summary>
        /// When discovery first saw the camera, or null when it was added by hand.
        /// </summary>
        public DateTime? DiscoveredUtc { get; set; } = null;

        /// <summary>
        /// True when the record is in effect.
        /// </summary>
        public bool Active { get; set; } = true;

        /// <summary>
        /// When the record was created.
        /// </summary>
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// When the record was last changed.
        /// </summary>
        public DateTime LastUpdateUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Camera password. Accepted on create and update, and never returned. Null leaves the stored password unchanged, and an empty string clears it.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Password { get; set; } = null;

        /// <summary>
        /// Address of the camera's own web page, where its own settings are, or null when the address is unknown.
        /// </summary>
        public string? WebUrl
        {
            get
            {
                if (String.IsNullOrWhiteSpace(Hostname)) return null;
                return "http://" + (Hostname.Contains(':') ? "[" + Hostname.Trim('[', ']') + "]" : Hostname) + "/";
            }
        }

        /// <summary>
        /// True when a password is stored.
        /// </summary>
        public bool HasPassword
        {
            get
            {
                return !String.IsNullOrEmpty(PasswordEncrypted);
            }
        }

        #endregion

        #region Private-Members

        private string _Id = IdGenerator.Generate("cam_");
        private string _Name = "Unnamed";
        private int _OnvifPort = 80;
        private int _MotionSensitivity = 50;
        private string? _MotionZones = null;
        private int? _StillRetentionHours = null;

        #endregion
    }
}

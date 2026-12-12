namespace Wink.Core.Models
{
    using System;
    using System.Text.Json.Serialization;
    using Wink.Core.Enums;
    using Wink.Core.Helpers;

    /// <summary>
    /// Something that happened on a camera.
    /// </summary>
    public class CameraEvent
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
        /// Camera identifier.
        /// </summary>
        public string CameraId { get; set; } = String.Empty;

        /// <summary>
        /// Kind of event.
        /// </summary>
        public CameraEventTypeEnum EventType { get; set; } = CameraEventTypeEnum.Motion;

        /// <summary>
        /// Start of the event.
        /// </summary>
        public DateTime StartUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// End of the event, or null while it continues.
        /// </summary>
        public DateTime? EndUtc { get; set; } = null;

        /// <summary>
        /// Peak share of the picture that changed, 0 to 1, for motion.
        /// </summary>
        public double Score { get; set; } = 0;

        /// <summary>
        /// Short description.
        /// </summary>
        public string? Message { get; set; } = null;

        /// <summary>
        /// Path relative to the storage directory. Never serialized.
        /// </summary>
        [JsonIgnore]
        public string? SnapshotPath { get; set; } = null;

        /// <summary>
        /// Description written by the AI model, when analysis is on.
        /// </summary>
        public string? Summary { get; set; } = null;

        /// <summary>
        /// True when someone has reviewed the event.
        /// </summary>
        public bool Acknowledged { get; set; } = false;

        /// <summary>
        /// When the event was acknowledged.
        /// </summary>
        public DateTime? AcknowledgedUtc { get; set; } = null;

        /// <summary>
        /// Who acknowledged the event.
        /// </summary>
        public string? AcknowledgedBy { get; set; } = null;

        /// <summary>
        /// When the record was created.
        /// </summary>
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// When the record was last changed.
        /// </summary>
        public DateTime LastUpdateUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Relative URL of the snapshot, valid for a limited time. Null when there is no snapshot.
        /// </summary>
        public string? SnapshotUrl { get; set; } = null;

        #endregion

        #region Private-Members

        private string _Id = IdGenerator.Generate("evt_");

        #endregion
    }
}

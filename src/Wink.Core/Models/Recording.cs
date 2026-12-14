namespace Wink.Core.Models
{
    using System;
    using System.Text.Json.Serialization;
    using Wink.Core.Helpers;

    /// <summary>
    /// One recorded video segment.
    /// </summary>
    public class Recording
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
        /// Start of the segment.
        /// </summary>
        public DateTime StartUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// End of the segment.
        /// </summary>
        public DateTime EndUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Length in milliseconds.
        /// </summary>
        public long DurationMs { get; set; } = 0;

        /// <summary>
        /// File size in bytes.
        /// </summary>
        public long SizeBytes { get; set; } = 0;

        /// <summary>
        /// Path relative to the storage directory. Never serialized.
        /// </summary>
        [JsonIgnore]
        public string? FilePath { get; set; } = null;

        /// <summary>
        /// True when motion was detected during the segment.
        /// </summary>
        public bool HasMotion { get; set; } = false;

        /// <summary>
        /// True when motion detection was running for the whole segment. Only such a segment can be deleted for having no
        /// motion, because without detection nobody knows whether something happened.
        /// </summary>
        public bool MotionWatched { get; set; } = false;

        /// <summary>
        /// When the record was created.
        /// </summary>
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// When the record was last changed.
        /// </summary>
        public DateTime LastUpdateUtc { get; set; } = DateTime.UtcNow;

        #endregion

        #region Private-Members

        private string _Id = IdGenerator.Generate("rec_");

        #endregion
    }
}

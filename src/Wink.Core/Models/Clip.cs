namespace Wink.Core.Models
{
    using System;
    using System.Text.Json.Serialization;
    using Wink.Core.Enums;
    using Wink.Core.Helpers;

    /// <summary>
    /// A piece of video saved from the recordings. It stays when the recordings it came from are removed.
    /// </summary>
    public class Clip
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
        /// Camera identifier. The camera may have been deleted since.
        /// </summary>
        public string CameraId { get; set; } = String.Empty;

        /// <summary>
        /// Name of the camera when the clip was saved.
        /// </summary>
        public string CameraName { get; set; } = String.Empty;

        /// <summary>
        /// Name.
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
        /// Start of the video.
        /// </summary>
        public DateTime StartUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// End of the video.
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
        /// State.
        /// </summary>
        public ClipStatusEnum Status { get; set; } = ClipStatusEnum.Processing;

        /// <summary>
        /// Why the clip failed, or what is missing from it.
        /// </summary>
        public string? StatusMessage { get; set; } = null;

        /// <summary>
        /// File, relative to the storage directory.
        /// </summary>
        [JsonIgnore]
        public string? FilePath { get; set; } = null;

        /// <summary>
        /// Who saved the clip.
        /// </summary>
        public string? CreatedBy { get; set; } = null;

        /// <summary>
        /// Key of the public link to the clip, or null when the clip is not shared. Anyone with the link can watch and
        /// download the clip, without signing in.
        /// </summary>
        public string? ShareToken { get; set; } = null;

        /// <summary>
        /// When the clip was shared, or null when it is not shared.
        /// </summary>
        public DateTime? SharedUtc { get; set; } = null;

        /// <summary>
        /// When the clip is removed, from Clips.RetentionDays in settings. Null when clips are kept for good. Not stored.
        /// </summary>
        public DateTime? ExpiresUtc { get; set; } = null;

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

        private string _Id = IdGenerator.Generate("clp_");
        private string _Name = "Clip";

        #endregion
    }
}

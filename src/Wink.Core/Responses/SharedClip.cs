namespace Wink.Core.Responses
{
    using System;
    using Wink.Core.Enums;
    using Wink.Core.Models;

    /// <summary>
    /// What a public link shows of a clip. It leaves out who saved the clip and where its file is.
    /// </summary>
    public class SharedClip
    {
        #region Public-Members

        /// <summary>
        /// Name.
        /// </summary>
        public string Name { get; set; } = String.Empty;

        /// <summary>
        /// Name of the camera when the clip was saved.
        /// </summary>
        public string CameraName { get; set; } = String.Empty;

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
        /// State. The video can be played only when it is Ready.
        /// </summary>
        public ClipStatusEnum Status { get; set; } = ClipStatusEnum.Processing;

        /// <summary>
        /// When the clip and its link are removed, or null when they are kept for good.
        /// </summary>
        public DateTime? ExpiresUtc { get; set; } = null;

        /// <summary>
        /// The video, relative to the server, or null until the clip is ready. Add ?download=true to save the file.
        /// </summary>
        public string? VideoUrl { get; set; } = null;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        public SharedClip()
        {
        }

        /// <summary>
        /// Instantiate from a clip.
        /// </summary>
        /// <param name="clip">Clip.</param>
        /// <param name="expiresUtc">When the clip is removed, or null.</param>
        /// <param name="videoUrl">The video, or null until the clip is ready.</param>
        /// <returns>What the link shows.</returns>
        public static SharedClip FromClip(Clip clip, DateTime? expiresUtc, string? videoUrl)
        {
            if (clip == null) throw new ArgumentNullException(nameof(clip));
            return new SharedClip
            {
                Name = clip.Name,
                CameraName = clip.CameraName,
                StartUtc = clip.StartUtc,
                EndUtc = clip.EndUtc,
                DurationMs = clip.DurationMs,
                SizeBytes = clip.SizeBytes,
                Status = clip.Status,
                ExpiresUtc = expiresUtc,
                VideoUrl = videoUrl
            };
        }

        #endregion
    }
}

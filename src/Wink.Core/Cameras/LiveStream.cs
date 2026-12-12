namespace Wink.Core.Cameras
{
    using System;

    /// <summary>
    /// One running live stream.
    /// </summary>
    public class LiveStream
    {
        #region Public-Members

        /// <summary>
        /// Camera identifier.
        /// </summary>
        public string CameraId { get; }

        /// <summary>
        /// Directory that holds the playlist and its segments.
        /// </summary>
        public string Directory { get; }

        /// <summary>
        /// ffmpeg process.
        /// </summary>
        public MediaProcess Process { get; }

        /// <summary>
        /// When a viewer last asked for a file.
        /// </summary>
        public DateTime LastAccessUtc { get; set; } = DateTime.UtcNow;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="cameraId">Camera identifier.</param>
        /// <param name="directory">Directory.</param>
        /// <param name="process">ffmpeg process.</param>
        public LiveStream(string cameraId, string directory, MediaProcess process)
        {
            CameraId = cameraId ?? throw new ArgumentNullException(nameof(cameraId));
            Directory = directory ?? throw new ArgumentNullException(nameof(directory));
            Process = process ?? throw new ArgumentNullException(nameof(process));
        }

        #endregion
    }
}

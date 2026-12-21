namespace Wink.Core.Cameras
{
    using System;

    /// <summary>
    /// A finished file of a camera's smaller stream. It has no database row: its name holds its start and length.
    /// </summary>
    public class LowRecording
    {
        #region Public-Members

        /// <summary>
        /// Identifier, the file name without its extension: the start (yyyyMMddTHHmmssfff) and the length in milliseconds.
        /// </summary>
        public string Id { get; }

        /// <summary>
        /// Camera identifier.
        /// </summary>
        public string CameraId { get; }

        /// <summary>
        /// Start of the video.
        /// </summary>
        public DateTime StartUtc { get; }

        /// <summary>
        /// End of the video.
        /// </summary>
        public DateTime EndUtc { get; }

        /// <summary>
        /// Path relative to the storage root.
        /// </summary>
        public string FilePath { get; }

        /// <summary>
        /// Size in bytes.
        /// </summary>
        public long SizeBytes { get; }

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="id">Identifier.</param>
        /// <param name="cameraId">Camera identifier.</param>
        /// <param name="startUtc">Start.</param>
        /// <param name="endUtc">End.</param>
        /// <param name="filePath">Path relative to the storage root.</param>
        /// <param name="sizeBytes">Size in bytes.</param>
        public LowRecording(string id, string cameraId, DateTime startUtc, DateTime endUtc, string filePath, long sizeBytes)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            CameraId = cameraId ?? throw new ArgumentNullException(nameof(cameraId));
            StartUtc = startUtc;
            EndUtc = endUtc;
            FilePath = filePath ?? throw new ArgumentNullException(nameof(filePath));
            SizeBytes = sizeBytes;
        }

        #endregion
    }
}

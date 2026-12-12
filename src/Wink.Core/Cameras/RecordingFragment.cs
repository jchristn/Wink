namespace Wink.Core.Cameras
{
    /// <summary>
    /// A part of a recording file that starts with a key frame, so playback can start here.
    /// </summary>
    public class RecordingFragment
    {
        #region Public-Members

        /// <summary>
        /// Position in the file.
        /// </summary>
        public long Offset { get; }

        /// <summary>
        /// Size in bytes.
        /// </summary>
        public long Size { get; }

        /// <summary>
        /// Start, in seconds from the beginning of the recording.
        /// </summary>
        public double StartSeconds { get; }

        /// <summary>
        /// Length in seconds.
        /// </summary>
        public double DurationSeconds { get; }

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="offset">Position in the file.</param>
        /// <param name="size">Size in bytes.</param>
        /// <param name="startSeconds">Start in seconds.</param>
        /// <param name="durationSeconds">Length in seconds.</param>
        public RecordingFragment(long offset, long size, double startSeconds, double durationSeconds)
        {
            Offset = offset;
            Size = size;
            StartSeconds = startSeconds;
            DurationSeconds = durationSeconds;
        }

        #endregion
    }
}

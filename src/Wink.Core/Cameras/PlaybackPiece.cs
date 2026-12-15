namespace Wink.Core.Cameras
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Wink.Core.Models;

    /// <summary>
    /// One recording in a playlist: a finished one, or one that is still being written.
    /// </summary>
    public class PlaybackPiece
    {
        #region Public-Members

        /// <summary>
        /// When it starts.
        /// </summary>
        public DateTime StartUtc { get; }

        /// <summary>
        /// Parts that can be played, in order.
        /// </summary>
        public IReadOnlyList<RecordingFragment> Fragments { get; }

        /// <summary>
        /// Finished recording, or null.
        /// </summary>
        public Recording? Recording { get; }

        /// <summary>
        /// File that is still being written or kept for its viewers, or null.
        /// </summary>
        public OpenRecording? Open { get; }

        /// <summary>
        /// Size of the header of a finished recording.
        /// </summary>
        public long HeaderBytes { get; }

        /// <summary>
        /// Length in seconds.
        /// </summary>
        public double DurationSeconds
        {
            get
            {
                return Fragments.Sum(f => f.DurationSeconds);
            }
        }

        /// <summary>
        /// When it ends, as far as it can be played.
        /// </summary>
        public DateTime EndUtc
        {
            get
            {
                return StartUtc.AddSeconds(DurationSeconds);
            }
        }

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="startUtc">When it starts.</param>
        /// <param name="fragments">Parts, in order.</param>
        /// <param name="recording">Finished recording, or null.</param>
        /// <param name="open">Open file, or null.</param>
        /// <param name="headerBytes">Size of the header of a finished recording.</param>
        public PlaybackPiece(DateTime startUtc, IReadOnlyList<RecordingFragment> fragments, Recording? recording, OpenRecording? open, long headerBytes = 0)
        {
            StartUtc = startUtc;
            Fragments = fragments ?? throw new ArgumentNullException(nameof(fragments));
            Recording = recording;
            Open = open;
            HeaderBytes = headerBytes;
        }

        #endregion
    }
}

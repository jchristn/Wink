namespace Wink.Core.Cameras
{
    using System.Collections.Generic;
    using Wink.Core.Responses;

    /// <summary>
    /// What a playlist of a range will hold, in the quality asked for, and which qualities the range has.
    /// </summary>
    public class PlaybackPlan
    {
        #region Public-Members

        /// <summary>
        /// Pieces of the playlist. Empty when there is no video in the range.
        /// </summary>
        public List<PlaybackSpan> Spans { get; set; } = new List<PlaybackSpan>();

        /// <summary>
        /// True when the playlist is in low quality: the camera's smaller stream, and the main stream where that is missing.
        /// </summary>
        public bool Low { get; set; } = false;

        /// <summary>
        /// Average bits per second of the main recordings in the range, or null without them.
        /// </summary>
        public long? HighBitsPerSecond { get; set; } = null;

        /// <summary>
        /// Average bits per second of the smaller stream in the range, or null when it was not recorded there.
        /// </summary>
        public long? LowBitsPerSecond { get; set; } = null;

        #endregion
    }
}

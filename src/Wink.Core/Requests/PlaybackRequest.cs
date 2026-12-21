namespace Wink.Core.Requests
{
    using System;

    /// <summary>
    /// Time to play back.
    /// </summary>
    public class PlaybackRequest
    {
        #region Public-Members

        /// <summary>
        /// Start.
        /// </summary>
        public DateTime FromUtc { get; set; } = DateTime.MinValue;

        /// <summary>
        /// End, at most two hours after FromUtc. Defaults to one hour after it.
        /// </summary>
        public DateTime? ToUtc { get; set; } = null;

        /// <summary>
        /// True to get a playlist that grows while the range is still being recorded, at most 10 minutes from now on.
        /// </summary>
        public bool Follow { get; set; } = false;

        /// <summary>
        /// "high" (default) for the camera's main stream, or "low" for its smaller stream, which needs much less bandwidth. When
        /// the smaller stream was not recorded in the range, the playlist is in high quality.
        /// </summary>
        public string? Quality { get; set; } = null;

        #endregion
    }
}

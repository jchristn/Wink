namespace Wink.Core.Responses
{
    using System;

    /// <summary>
    /// One piece of a playback playlist. Add up the durations to turn a player position into a time of day.
    /// </summary>
    public class PlaybackSpan
    {
        #region Public-Members

        /// <summary>
        /// When this piece was recorded.
        /// </summary>
        public DateTime StartUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Its length in the playlist.
        /// </summary>
        public double DurationSeconds { get; set; } = 0;

        #endregion
    }
}

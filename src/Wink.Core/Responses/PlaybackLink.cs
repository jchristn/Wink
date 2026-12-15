namespace Wink.Core.Responses
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// A temporary playlist of recorded video.
    /// </summary>
    public class PlaybackLink
    {
        #region Public-Members

        /// <summary>
        /// HLS playlist, relative to the server.
        /// </summary>
        public string Url { get; set; } = String.Empty;

        /// <summary>
        /// When the link stops working.
        /// </summary>
        public DateTime ExpiresUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Type of the playlist.
        /// </summary>
        public string ContentType { get; set; } = String.Empty;

        /// <summary>
        /// Start of the range.
        /// </summary>
        public DateTime FromUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// End of the range.
        /// </summary>
        public DateTime ToUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Pieces, in playing order.
        /// </summary>
        public List<PlaybackSpan> Spans { get; set; } = new List<PlaybackSpan>();

        /// <summary>
        /// True when the playlist still grows, because Follow was set and the range is still being recorded.
        /// </summary>
        public bool Growing { get; set; } = false;

        #endregion
    }
}

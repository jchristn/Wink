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

        /// <summary>
        /// Quality of the playlist: "high" for the camera's main stream, "low" for its smaller stream. Low uses the main stream
        /// where the smaller one was not recorded, so it never has less video than high.
        /// </summary>
        public string Quality { get; set; } = "high";

        /// <summary>
        /// Qualities that the range can be played in, with their bit rates. Low is missing when the smaller stream was not
        /// recorded in the range.
        /// </summary>
        public List<PlaybackQuality> Qualities { get; set; } = new List<PlaybackQuality>();

        #endregion
    }
}

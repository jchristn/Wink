namespace Wink.Core.Responses
{
    using System;

    /// <summary>
    /// A quality that recorded video of a range can be played in.
    /// </summary>
    public class PlaybackQuality
    {
        #region Public-Members

        /// <summary>
        /// "high" for the camera's main stream, "low" for its smaller stream.
        /// </summary>
        public string Name { get; set; } = String.Empty;

        /// <summary>
        /// Average bits per second of the video in the range, or 0 when unknown.
        /// </summary>
        public long BitsPerSecond { get; set; } = 0;

        #endregion
    }
}

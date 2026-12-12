namespace Wink.Core.Responses
{
    /// <summary>
    /// Result of opening a stream.
    /// </summary>
    public class StreamTestResult
    {
        /// <summary>
        /// True when video could be read.
        /// </summary>
        public bool Success { get; set; } = false;

        /// <summary>
        /// Why the test failed.
        /// </summary>
        public string? Message { get; set; } = null;

        /// <summary>
        /// Video codec.
        /// </summary>
        public string? VideoCodec { get; set; } = null;

        /// <summary>
        /// Width in pixels.
        /// </summary>
        public int Width { get; set; } = 0;

        /// <summary>
        /// Height in pixels.
        /// </summary>
        public int Height { get; set; } = 0;

        /// <summary>
        /// Frames per second.
        /// </summary>
        public double FramesPerSecond { get; set; } = 0;

        /// <summary>
        /// Audio codec, or null when there is no audio.
        /// </summary>
        public string? AudioCodec { get; set; } = null;
    }
}

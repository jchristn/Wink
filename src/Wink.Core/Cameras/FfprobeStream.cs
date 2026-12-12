namespace Wink.Core.Cameras
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// A stream in ffprobe output.
    /// </summary>
    public class FfprobeStream
    {
        /// <summary>
        /// Kind of stream.
        /// </summary>
        [JsonPropertyName("codec_type")]
        public string? CodecType { get; set; } = null;

        /// <summary>
        /// Codec.
        /// </summary>
        [JsonPropertyName("codec_name")]
        public string? CodecName { get; set; } = null;

        /// <summary>
        /// Width.
        /// </summary>
        [JsonPropertyName("width")]
        public int Width { get; set; } = 0;

        /// <summary>
        /// Height.
        /// </summary>
        [JsonPropertyName("height")]
        public int Height { get; set; } = 0;

        /// <summary>
        /// Average frame rate as a fraction.
        /// </summary>
        [JsonPropertyName("avg_frame_rate")]
        public string? AvgFrameRate { get; set; } = null;
    }
}

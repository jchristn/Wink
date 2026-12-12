namespace Wink.Core.Cameras
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// The container in ffprobe output.
    /// </summary>
    public class FfprobeFormat
    {
        /// <summary>
        /// Duration in seconds.
        /// </summary>
        [JsonPropertyName("duration")]
        public string? Duration { get; set; } = null;
    }
}

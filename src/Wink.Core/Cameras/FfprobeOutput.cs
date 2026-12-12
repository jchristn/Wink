namespace Wink.Core.Cameras
{
    using System.Collections.Generic;
    using System.Text.Json.Serialization;

    /// <summary>
    /// The parts of ffprobe output that Wink reads.
    /// </summary>
    public class FfprobeOutput
    {
        /// <summary>
        /// Streams.
        /// </summary>
        [JsonPropertyName("streams")]
        public List<FfprobeStream> Streams { get; set; } = new List<FfprobeStream>();

        /// <summary>
        /// Container.
        /// </summary>
        [JsonPropertyName("format")]
        public FfprobeFormat? Format { get; set; } = null;
    }
}

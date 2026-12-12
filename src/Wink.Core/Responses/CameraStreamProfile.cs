namespace Wink.Core.Responses
{
    /// <summary>
    /// A video stream that a camera offers.
    /// </summary>
    public class CameraStreamProfile
    {
        /// <summary>
        /// ONVIF profile token.
        /// </summary>
        public string? Token { get; set; } = null;

        /// <summary>
        /// Profile name.
        /// </summary>
        public string? Name { get; set; } = null;

        /// <summary>
        /// Video codec.
        /// </summary>
        public string? Codec { get; set; } = null;

        /// <summary>
        /// Width in pixels.
        /// </summary>
        public int Width { get; set; } = 0;

        /// <summary>
        /// Height in pixels.
        /// </summary>
        public int Height { get; set; } = 0;

        /// <summary>
        /// Stream URL without credentials.
        /// </summary>
        public string? Url { get; set; } = null;
    }
}

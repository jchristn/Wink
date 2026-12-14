namespace Wink.Core.Requests
{
    /// <summary>
    /// Changes to make on the camera itself. Leave a value null to keep it.
    /// </summary>
    public class CameraDeviceRequest
    {
        /// <summary>
        /// Text to write on the picture. An empty text hides it where the camera allows.
        /// </summary>
        public string? Label { get; set; } = null;

        /// <summary>
        /// Whether to set the camera clock to the time zone of the household, from settings.
        /// </summary>
        public bool SetClock { get; set; } = false;
    }
}

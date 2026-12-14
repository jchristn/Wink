namespace Wink.Core.Responses
{
    /// <summary>
    /// A way to talk to a camera, such as ONVIF or Hikvision ISAPI, and what it can do on this camera.
    /// </summary>
    public class CameraInterface
    {
        /// <summary>
        /// Name, such as ONVIF, Hikvision ISAPI, Dahua HTTP API, or Axis VAPIX.
        /// </summary>
        public string Name { get; set; } = "";

        /// <summary>
        /// Whether the camera answered on it.
        /// </summary>
        public bool Answered { get; set; } = false;

        /// <summary>
        /// Whether it needs the camera user name and password, and Wink has none or they were refused.
        /// </summary>
        public bool NeedsSignIn { get; set; } = false;

        /// <summary>
        /// Whether the text on the picture can be changed through it.
        /// </summary>
        public bool CanSetLabel { get; set; } = false;

        /// <summary>
        /// Whether the time zone of the camera clock can be changed through it.
        /// </summary>
        public bool CanSetClock { get; set; } = false;

        /// <summary>
        /// Why it cannot be used, or null.
        /// </summary>
        public string? Message { get; set; } = null;
    }
}

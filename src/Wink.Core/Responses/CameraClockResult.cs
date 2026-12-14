namespace Wink.Core.Responses
{
    using System;

    /// <summary>
    /// What happened to the clock of one camera.
    /// </summary>
    public class CameraClockResult
    {
        /// <summary>
        /// Camera.
        /// </summary>
        public string CameraId { get; set; } = String.Empty;

        /// <summary>
        /// Camera name.
        /// </summary>
        public string CameraName { get; set; } = String.Empty;

        /// <summary>
        /// Whether the camera shows the time of the household now.
        /// </summary>
        public bool Success { get; set; } = false;

        /// <summary>
        /// Whether Wink changed the camera.
        /// </summary>
        public bool Changed { get; set; } = false;

        /// <summary>
        /// Time on the camera clock afterwards.
        /// </summary>
        public string? CameraTime { get; set; } = null;

        /// <summary>
        /// What went wrong, or null.
        /// </summary>
        public string? Message { get; set; } = null;
    }
}

namespace Wink.Core.Responses
{
    using System;

    /// <summary>
    /// One camera in a phone's or a channel's camera list.
    /// </summary>
    public class NotificationCamera
    {
        #region Public-Members

        /// <summary>
        /// Camera identifier.
        /// </summary>
        public string CameraId { get; set; } = String.Empty;

        /// <summary>
        /// Camera name.
        /// </summary>
        public string CameraName { get; set; } = String.Empty;

        #endregion
    }
}

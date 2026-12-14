namespace Wink.Core.Settings
{
    using System;

    /// <summary>
    /// Settings that Wink applies to the cameras themselves.
    /// </summary>
    public class CameraSettings
    {
        #region Public-Members

        /// <summary>
        /// Time zone of the household, as an IANA name such as America/Los_Angeles. The cameras write the time on their
        /// picture in this zone. Null leaves the camera clocks alone.
        /// </summary>
        public string? TimeZone
        {
            get
            {
                return _TimeZone;
            }
            set
            {
                _TimeZone = String.IsNullOrWhiteSpace(value) ? null : value.Trim();
            }
        }

        /// <summary>
        /// Whether Wink checks the camera clocks every few hours, and sets the time zone of any camera that shows another one.
        /// </summary>
        public bool KeepClocksSet { get; set; } = true;

        #endregion

        #region Private-Members

        private string? _TimeZone = null;

        #endregion
    }
}

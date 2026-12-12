namespace Wink.Core.Settings
{
    using System;

    /// <summary>
    /// Motion detection.
    /// </summary>
    public class MotionSettings
    {
        #region Public-Members

        /// <summary>
        /// True to detect motion. When false, no camera detects motion.
        /// </summary>
        public bool Enable { get; set; } = true;

        /// <summary>
        /// Frames to compare per second, 1 to 10. Default 2.
        /// </summary>
        public int FramesPerSecond
        {
            get
            {
                return _FramesPerSecond;
            }
            set
            {
                _FramesPerSecond = Math.Clamp(value, 1, 10);
            }
        }

        /// <summary>
        /// Seconds without motion that end an event, 1 to 300. Default 10.
        /// </summary>
        public int CooldownSeconds
        {
            get
            {
                return _CooldownSeconds;
            }
            set
            {
                _CooldownSeconds = Math.Clamp(value, 1, 300);
            }
        }

        #endregion

        #region Private-Members

        private int _FramesPerSecond = 2;
        private int _CooldownSeconds = 10;

        #endregion
    }
}

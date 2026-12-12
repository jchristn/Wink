namespace Wink.Core.Settings
{
    using System;

    /// <summary>
    /// Saved clips.
    /// </summary>
    public class ClipSettings
    {
        #region Public-Members

        /// <summary>
        /// Days that a clip is kept before it is deleted. 0 keeps clips for good. Between 0 and 36500.
        /// </summary>
        public int RetentionDays
        {
            get
            {
                return _RetentionDays;
            }
            set
            {
                _RetentionDays = Math.Clamp(value, 0, 36500);
            }
        }

        /// <summary>
        /// Longest clip that can be saved, in minutes. Between 1 and 720.
        /// </summary>
        public int MaxMinutes
        {
            get
            {
                return _MaxMinutes;
            }
            set
            {
                _MaxMinutes = Math.Clamp(value, 1, 720);
            }
        }

        #endregion

        #region Private-Members

        private int _RetentionDays = 30;
        private int _MaxMinutes = 60;

        #endregion
    }
}

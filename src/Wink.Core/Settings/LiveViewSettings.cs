namespace Wink.Core.Settings
{
    using System;

    /// <summary>
    /// Live view.
    /// </summary>
    public class LiveViewSettings
    {
        #region Public-Members

        /// <summary>
        /// Length of one live video segment in seconds, 1 to 10. Shorter is closer to real time. Default 1.
        /// </summary>
        public int SegmentSeconds
        {
            get
            {
                return _SegmentSeconds;
            }
            set
            {
                _SegmentSeconds = Math.Clamp(value, 1, 10);
            }
        }

        /// <summary>
        /// Seconds without a viewer before a live stream stops, 10 to 600. Default 30.
        /// </summary>
        public int IdleTimeoutSeconds
        {
            get
            {
                return _IdleTimeoutSeconds;
            }
            set
            {
                _IdleTimeoutSeconds = Math.Clamp(value, 10, 600);
            }
        }

        /// <summary>
        /// Most cameras streaming at once, 1 to 256. Default 16.
        /// </summary>
        public int MaxStreams
        {
            get
            {
                return _MaxStreams;
            }
            set
            {
                _MaxStreams = Math.Clamp(value, 1, 256);
            }
        }

        #endregion

        #region Private-Members

        private int _SegmentSeconds = 1;
        private int _IdleTimeoutSeconds = 30;
        private int _MaxStreams = 16;

        #endregion
    }
}

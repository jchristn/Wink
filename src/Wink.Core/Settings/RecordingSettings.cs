namespace Wink.Core.Settings
{
    using System;

    /// <summary>
    /// Recording and storage limits.
    /// </summary>
    public class RecordingSettings
    {
        #region Public-Members

        /// <summary>
        /// True to record. When false, no camera records.
        /// </summary>
        public bool Enable { get; set; } = true;

        /// <summary>
        /// True to also record each camera's second, smaller stream when it has one, so that recorded video can be watched in
        /// low quality on a slow connection, such as a phone network. It is kept as long as the main recording. Uses about 10 to
        /// 25 percent more disk space. Default true.
        /// </summary>
        public bool LowQuality { get; set; } = true;

        /// <summary>
        /// Hours that recorded video is kept before it is deleted. Saved clips have their own limit in Clips.RetentionDays. Between 1 and 87600.
        /// </summary>
        public int RetentionHours
        {
            get
            {
                return _RetentionHours;
            }
            set
            {
                _RetentionHours = Math.Clamp(value, 1, 87600);
            }
        }

        /// <summary>
        /// Length of one recording file in seconds, 5 to 3600. Default 60.
        /// </summary>
        public int SegmentSeconds
        {
            get
            {
                return _SegmentSeconds;
            }
            set
            {
                _SegmentSeconds = Math.Clamp(value, 5, 3600);
            }
        }

        /// <summary>
        /// Seconds of video to keep before and after motion, 0 to 600, for cameras that record on motion. Default 30.
        /// </summary>
        public int MotionPaddingSeconds
        {
            get
            {
                return _MotionPaddingSeconds;
            }
            set
            {
                _MotionPaddingSeconds = Math.Clamp(value, 0, 600);
            }
        }

        /// <summary>
        /// Most disk space recordings may use in gigabytes, 0 for no limit. The oldest recordings are removed first, and protected recordings are never removed. Default 0.
        /// </summary>
        public int MaxStorageGigabytes
        {
            get
            {
                return _MaxStorageGigabytes;
            }
            set
            {
                _MaxStorageGigabytes = Math.Clamp(value, 0, 1048576);
            }
        }

        /// <summary>
        /// Free disk space to preserve in gigabytes, 0 to turn off. Default 5.
        /// </summary>
        public int MinimumFreeGigabytes
        {
            get
            {
                return _MinimumFreeGigabytes;
            }
            set
            {
                _MinimumFreeGigabytes = Math.Clamp(value, 0, 1048576);
            }
        }

        #endregion

        #region Private-Members

        private int _RetentionHours = 168;
        private int _SegmentSeconds = 60;
        private int _MotionPaddingSeconds = 30;
        private int _MaxStorageGigabytes = 0;
        private int _MinimumFreeGigabytes = 5;

        #endregion
    }
}

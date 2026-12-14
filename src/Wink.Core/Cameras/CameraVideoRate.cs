namespace Wink.Core.Cameras
{
    using System;

    /// <summary>
    /// How fast one camera's video arrives and how long it is kept, for the storage estimate.
    /// </summary>
    public class CameraVideoRate
    {
        #region Public-Members

        /// <summary>
        /// Camera identifier.
        /// </summary>
        public string CameraId { get; set; } = String.Empty;

        /// <summary>
        /// Bytes per hour of all video, 0 or more.
        /// </summary>
        public long BytesPerHour
        {
            get
            {
                return _BytesPerHour;
            }
            set
            {
                _BytesPerHour = Math.Max(0, value);
            }
        }

        /// <summary>
        /// Bytes per hour of the video with motion, 0 to BytesPerHour.
        /// </summary>
        public long MotionBytesPerHour
        {
            get
            {
                return Math.Min(_MotionBytesPerHour, _BytesPerHour);
            }
            set
            {
                _MotionBytesPerHour = Math.Max(0, value);
            }
        }

        /// <summary>
        /// Hours that video without motion is kept, or null when all video is kept for the full retention.
        /// </summary>
        public int? StillHours { get; set; } = null;

        #endregion

        #region Private-Members

        private long _BytesPerHour = 0;
        private long _MotionBytesPerHour = 0;

        #endregion

        #region Public-Methods

        /// <summary>
        /// Space that the newest hours of this camera's video take: all of it for the first StillHours, and only the video
        /// with motion after that.
        /// </summary>
        /// <param name="hours">Hours of history, 0 or more.</param>
        /// <returns>Bytes.</returns>
        public double BytesFor(double hours)
        {
            if (hours <= 0) return 0;
            if (StillHours == null || hours <= StillHours.Value) return BytesPerHour * hours;
            return (BytesPerHour * (double)StillHours.Value) + (MotionBytesPerHour * (hours - StillHours.Value));
        }

        #endregion
    }
}

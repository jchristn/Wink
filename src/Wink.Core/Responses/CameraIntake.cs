namespace Wink.Core.Responses
{
    using System;

    /// <summary>
    /// Video that one camera recorded in a period: how much, how much of it had motion, and the time it covers.
    /// </summary>
    public class CameraIntake
    {
        #region Public-Members

        /// <summary>
        /// Camera identifier.
        /// </summary>
        public string CameraId { get; set; } = String.Empty;

        /// <summary>
        /// Bytes recorded.
        /// </summary>
        public long Bytes { get; set; } = 0;

        /// <summary>
        /// Bytes of the segments with motion.
        /// </summary>
        public long MotionBytes { get; set; } = 0;

        /// <summary>
        /// Start of the oldest recording in the period, or null when there is none.
        /// </summary>
        public DateTime? FirstStartUtc { get; set; } = null;

        /// <summary>
        /// End of the newest recording in the period, or null when there is none.
        /// </summary>
        public DateTime? LastEndUtc { get; set; } = null;

        /// <summary>
        /// Time the recordings cover, from the start of the oldest to the end of the newest. Zero when there are none.
        /// </summary>
        public TimeSpan Covered
        {
            get
            {
                if (FirstStartUtc == null || LastEndUtc == null || LastEndUtc.Value <= FirstStartUtc.Value) return TimeSpan.Zero;
                return LastEndUtc.Value - FirstStartUtc.Value;
            }
        }

        #endregion
    }
}

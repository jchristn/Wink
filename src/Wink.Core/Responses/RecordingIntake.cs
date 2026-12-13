namespace Wink.Core.Responses
{
    using System;

    /// <summary>
    /// Video recorded in a period: how much, and the time it covers.
    /// </summary>
    public class RecordingIntake
    {
        #region Public-Members

        /// <summary>
        /// Bytes recorded.
        /// </summary>
        public long Bytes { get; set; } = 0;

        /// <summary>
        /// Start of the oldest recording in the period, or null when there is none.
        /// </summary>
        public DateTime? FirstStartUtc { get; set; } = null;

        /// <summary>
        /// End of the newest recording in the period, or null when there is none.
        /// </summary>
        public DateTime? LastEndUtc { get; set; } = null;

        /// <summary>
        /// Bytes per hour over the time the recordings cover, or null when they cover less than the given minimum.
        /// </summary>
        /// <param name="minimum">Shortest time that gives a usable rate.</param>
        /// <returns>Bytes per hour, or null.</returns>
        public long? BytesPerHour(TimeSpan minimum)
        {
            if (FirstStartUtc == null || LastEndUtc == null) return null;
            TimeSpan covered = LastEndUtc.Value - FirstStartUtc.Value;
            if (covered < minimum || covered <= TimeSpan.Zero) return null;
            return (long)(Bytes / covered.TotalHours);
        }

        #endregion
    }
}

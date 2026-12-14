namespace Wink.Core.Responses
{
    /// <summary>
    /// Motion of one camera in one bucket.
    /// </summary>
    public class EventHeatmapCell
    {
        /// <summary>
        /// Motion events that started in the bucket.
        /// </summary>
        public long Count { get; set; } = 0;

        /// <summary>
        /// Seconds of motion in the bucket, also from events that started earlier. An event that has not ended counts until now.
        /// </summary>
        public double MotionSeconds { get; set; } = 0;

        /// <summary>
        /// Highest score, 0 to 1, of the motion events that overlap the bucket. 0 when there was none.
        /// </summary>
        public double PeakScore { get; set; } = 0;
    }
}

namespace Wink.Core.Responses
{
    using System;

    /// <summary>
    /// A stretch of time with video.
    /// </summary>
    public class TimeSpanRange
    {
        #region Public-Members

        /// <summary>
        /// Start.
        /// </summary>
        public DateTime StartUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// End.
        /// </summary>
        public DateTime EndUtc { get; set; } = DateTime.UtcNow;

        #endregion
    }
}

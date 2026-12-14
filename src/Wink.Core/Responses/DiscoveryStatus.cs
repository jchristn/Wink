namespace Wink.Core.Responses
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// What discovery is doing.
    /// </summary>
    public class DiscoveryStatus
    {
        #region Public-Members

        /// <summary>
        /// Whether discovery is on.
        /// </summary>
        public bool Enabled { get; set; } = true;

        /// <summary>
        /// Whether a search is running now.
        /// </summary>
        public bool Running { get; set; } = false;

        /// <summary>
        /// Seconds between searches.
        /// </summary>
        public int IntervalSeconds { get; set; } = 60;

        /// <summary>
        /// End of the last search.
        /// </summary>
        public DateTime? LastRunUtc { get; set; } = null;

        /// <summary>
        /// Cameras that answered the last search.
        /// </summary>
        public int CamerasSeen { get; set; } = 0;

        /// <summary>
        /// Cameras the last search added.
        /// </summary>
        public int CamerasAdded { get; set; } = 0;

        /// <summary>
        /// Networks that are searched, in CIDR form.
        /// </summary>
        public List<string> Networks { get; set; } = new List<string>();

        /// <summary>
        /// True when the camera search is on and the server cannot tell which network the cameras are on. Add it to
        /// Discovery.Subnets in settings.
        /// </summary>
        public bool NeedsNetwork { get; set; } = false;

        /// <summary>
        /// What went wrong, if anything.
        /// </summary>
        public string? Message { get; set; } = null;

        #endregion
    }
}

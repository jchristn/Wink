namespace Wink.Core.Settings
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Automatic search for cameras on the network.
    /// </summary>
    public class DiscoverySettings
    {
        #region Public-Members

        /// <summary>
        /// Whether to search.
        /// </summary>
        public bool Enable { get; set; } = true;

        /// <summary>
        /// Seconds between searches. Between 15 and 86400.
        /// </summary>
        public int IntervalSeconds
        {
            get
            {
                return _IntervalSeconds;
            }
            set
            {
                _IntervalSeconds = Math.Clamp(value, 15, 86400);
            }
        }

        /// <summary>
        /// Time to wait for cameras to answer, in milliseconds. Between 500 and 30000.
        /// </summary>
        public int TimeoutMs
        {
            get
            {
                return _TimeoutMs;
            }
            set
            {
                _TimeoutMs = Math.Clamp(value, 500, 30000);
            }
        }

        /// <summary>
        /// Networks to search, in CIDR form, such as 192.168.1.0/24. Wink always searches the networks of the server's own
        /// interfaces. Inside Docker those are Docker's, so name the network of the cameras here.
        /// </summary>
        public List<string> Subnets
        {
            get
            {
                return _Subnets;
            }
            set
            {
                _Subnets = value ?? new List<string>();
            }
        }

        /// <summary>
        /// Whether to try every address of the networks, and not only listen for cameras that announce themselves. Docker needs this, because announcements do not reach a container.
        /// </summary>
        public bool ScanAddresses { get; set; } = true;

        /// <summary>
        /// Whether to also search the home network that people open Wink on. When someone signs in at http://192.168.1.10:8801, Wink searches 192.168.1.0/24.
        /// </summary>
        public bool LearnFromRequests { get; set; } = true;

        #endregion

        #region Private-Members

        private int _IntervalSeconds = 60;
        private int _TimeoutMs = 4000;
        private List<string> _Subnets = new List<string>();

        #endregion
    }
}

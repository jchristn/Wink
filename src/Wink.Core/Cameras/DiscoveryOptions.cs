namespace Wink.Core.Cameras
{
    using System;
    using System.Collections.Generic;
    using System.Net;

    /// <summary>
    /// Ports and limits that discovery uses. The defaults suit real cameras. Tests change them.
    /// </summary>
    public class DiscoveryOptions
    {
        #region Public-Members

        /// <summary>
        /// Ports where cameras usually serve RTSP.
        /// </summary>
        public int[] RtspPorts { get; set; } = new int[] { 554, 8554 };

        /// <summary>
        /// Ports where cameras usually serve ONVIF, most common first.
        /// </summary>
        public int[] OnvifPorts { get; set; } = new int[] { 80, 8000, 8080, 8899, 2020, 5000 };

        /// <summary>
        /// UDP port for WS-Discovery.
        /// </summary>
        public int WsDiscoveryPort { get; set; } = 3702;

        /// <summary>
        /// Port of the cameras' web pages and manufacturer interfaces.
        /// </summary>
        public int WebPort { get; set; } = 80;

        /// <summary>
        /// Whether to also ask with multicast on every interface.
        /// </summary>
        public bool UseMulticast { get; set; } = true;

        /// <summary>
        /// Networks of this machine's own interfaces, or null to read them from the operating system.
        /// </summary>
        public List<IPNetwork>? InterfaceNetworks { get; set; } = null;

        /// <summary>
        /// Addresses tried at the same time, 1 to 512. Default 128.
        /// </summary>
        public int Concurrency
        {
            get
            {
                return _Concurrency;
            }
            set
            {
                _Concurrency = Math.Clamp(value, 1, 512);
            }
        }

        /// <summary>
        /// Milliseconds to wait for a connection, 50 to 5000. Default 700.
        /// </summary>
        public int ConnectTimeoutMs
        {
            get
            {
                return _ConnectTimeoutMs;
            }
            set
            {
                _ConnectTimeoutMs = Math.Clamp(value, 50, 5000);
            }
        }

        /// <summary>
        /// Connections without an answer that may start within <see cref="UnansweredWindow"/>, 1 to 8192. Default 400. Docker Desktop keeps
        /// each of them open for 75 seconds, and at about 1000 it stops connecting anything, for every container. A network with more
        /// addresses is therefore tried in parts, over several searches.
        /// </summary>
        public int MaxUnanswered
        {
            get
            {
                return _MaxUnanswered;
            }
            set
            {
                _MaxUnanswered = Math.Clamp(value, 1, 8192);
            }
        }

        /// <summary>
        /// Time that <see cref="MaxUnanswered"/> counts for. Default 80 seconds.
        /// </summary>
        public TimeSpan UnansweredWindow { get; set; } = TimeSpan.FromSeconds(80);

        /// <summary>
        /// Searches a camera may miss before it counts as offline, 1 to 100. Default 3.
        /// </summary>
        public int MissesBeforeOffline
        {
            get
            {
                return _MissesBeforeOffline;
            }
            set
            {
                _MissesBeforeOffline = Math.Clamp(value, 1, 100);
            }
        }

        #endregion

        #region Private-Members

        private int _Concurrency = 128;
        private int _ConnectTimeoutMs = 700;
        private int _MaxUnanswered = 400;
        private int _MissesBeforeOffline = 3;

        #endregion
    }
}

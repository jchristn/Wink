namespace Wink.Relay.Core.Services
{
    using System.Collections.Generic;

    /// <summary>
    /// Result of one send request to Expo.
    /// </summary>
    public class PushSendResult
    {
        #region Public-Members

        /// <summary>
        /// HTTP status, or 0 when Expo could not be reached.
        /// </summary>
        public int StatusCode { get; set; } = 0;

        /// <summary>
        /// True when Expo answered 200 with one ticket per message.
        /// </summary>
        public bool Success { get; set; } = false;

        /// <summary>
        /// True when Expo asked the relay to slow down (HTTP 429), or the relay is backing off after that.
        /// </summary>
        public bool RateLimited { get; set; } = false;

        /// <summary>
        /// Why the request failed as a whole. Null on success.
        /// </summary>
        public string? Error { get; set; } = null;

        /// <summary>
        /// One ticket per message, in order, on success. Never null.
        /// </summary>
        public List<PushTicket> Tickets
        {
            get
            {
                return _Tickets;
            }
            set
            {
                _Tickets = value ?? new List<PushTicket>();
            }
        }

        /// <summary>
        /// Time spent, in milliseconds.
        /// </summary>
        public double DurationMs { get; set; } = 0;

        #endregion

        #region Private-Members

        private List<PushTicket> _Tickets = new List<PushTicket>();

        #endregion
    }
}

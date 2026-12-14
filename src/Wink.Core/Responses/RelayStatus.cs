namespace Wink.Core.Responses
{
    using System;

    /// <summary>
    /// Whether this server can send push alerts to the Wink app through the relay.
    /// </summary>
    public class RelayStatus
    {
        #region Public-Members

        /// <summary>
        /// Notifications.Relay.Enable in the settings.
        /// </summary>
        public bool Enabled { get; set; } = false;

        /// <summary>
        /// Address of the relay.
        /// </summary>
        public string Url { get; set; } = String.Empty;

        /// <summary>
        /// Whether this server has a credential for the relay.
        /// </summary>
        public bool Registered { get; set; } = false;

        /// <summary>
        /// This server's identifier at the relay, or null.
        /// </summary>
        public string? ServerId { get; set; } = null;

        /// <summary>
        /// When the relay last answered.
        /// </summary>
        public DateTime? LastContactUtc { get; set; } = null;

        /// <summary>
        /// The last error from the relay.
        /// </summary>
        public string? LastError { get; set; } = null;

        /// <summary>
        /// Phones registered at the relay for this server.
        /// </summary>
        public long DeviceCount { get; set; } = 0;

        #endregion
    }
}

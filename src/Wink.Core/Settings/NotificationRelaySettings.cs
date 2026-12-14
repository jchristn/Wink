namespace Wink.Core.Settings
{
    using System;

    /// <summary>
    /// The Wink relay, which passes alerts to the Wink app on phones through Apple and Google. Off by default.
    /// </summary>
    public class NotificationRelaySettings
    {
        #region Public-Members

        /// <summary>
        /// True to send alerts to the Wink app through the relay. Default false. When on, the relay sees each phone's push
        /// address and the text of each alert. ntfy and webhooks work without it.
        /// </summary>
        public bool Enable { get; set; } = false;

        /// <summary>
        /// Address of the relay. Default https://relay.usewink.net. Must be https; http is accepted only for 127.0.0.1.
        /// Environment variable WINK_RELAY_URL overrides it.
        /// </summary>
        public string Url
        {
            get
            {
                return _Url;
            }
            set
            {
                _Url = String.IsNullOrWhiteSpace(value) ? DefaultUrl : value.Trim().TrimEnd('/');
            }
        }

        /// <summary>
        /// This server's access key at the relay, set when it registers. Read-only through the API.
        /// Environment variable WINK_RELAY_ACCESS_KEY overrides it.
        /// </summary>
        public string? AccessKey { get; set; } = null;

        /// <summary>
        /// This server's secret key at the relay, set when it registers. Secret: masked in responses.
        /// Environment variable WINK_RELAY_SECRET_KEY overrides it.
        /// </summary>
        public string? SecretKey { get; set; } = null;

        /// <summary>
        /// Default relay address.
        /// </summary>
        public const string DefaultUrl = "https://relay.usewink.net";

        #endregion

        #region Private-Members

        private string _Url = DefaultUrl;

        #endregion
    }
}

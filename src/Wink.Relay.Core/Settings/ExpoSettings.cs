namespace Wink.Relay.Core.Settings
{
    using System;

    /// <summary>
    /// Expo's push service, which carries each alert to Apple or Google.
    /// </summary>
    public class ExpoSettings
    {
        #region Public-Members

        /// <summary>
        /// Expo access token of a robot user, sent as a bearer token. Required when the project has enhanced push security on.
        /// The environment variable WINK_RELAY_EXPO_ACCESS_TOKEN overrides it, and that is the only place it should be set.
        /// Never returned by the settings API.
        /// </summary>
        public string? AccessToken { get; set; } = null;

        /// <summary>
        /// Base URL of Expo's push service. Default "https://exp.host". Tests point it at a fake.
        /// </summary>
        /// <exception cref="ArgumentException">Thrown when the value is not an http or https URL.</exception>
        public string BaseUrl
        {
            get
            {
                return _BaseUrl;
            }
            set
            {
                Uri? uri;
                if (String.IsNullOrWhiteSpace(value) || !Uri.TryCreate(value.Trim(), UriKind.Absolute, out uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
                    throw new ArgumentException("Expo.BaseUrl must be an http or https URL.", nameof(BaseUrl));
                _BaseUrl = value.Trim().TrimEnd('/');
            }
        }

        /// <summary>
        /// Seconds to wait after a push before asking Expo for its receipt. Expo advises 15 minutes. Default 900. Minimum 0,
        /// maximum 86400.
        /// </summary>
        public int ReceiptDelaySeconds
        {
            get
            {
                return _ReceiptDelaySeconds;
            }
            set
            {
                _ReceiptDelaySeconds = Math.Clamp(value, 0, 86400);
            }
        }

        /// <summary>
        /// Receipt IDs per request to Expo. Expo accepts at most 1000. Default 1000. Minimum 1, maximum 1000.
        /// </summary>
        public int ReceiptBatchSize
        {
            get
            {
                return _ReceiptBatchSize;
            }
            set
            {
                _ReceiptBatchSize = Math.Clamp(value, 1, 1000);
            }
        }

        /// <summary>
        /// Seconds between receipt checks. Default 60. Minimum 5, maximum 3600.
        /// </summary>
        public int ReceiptIntervalSeconds
        {
            get
            {
                return _ReceiptIntervalSeconds;
            }
            set
            {
                _ReceiptIntervalSeconds = Math.Clamp(value, 5, 3600);
            }
        }

        /// <summary>
        /// Timeout of one request to Expo, in milliseconds. Default 10000. Minimum 1000, maximum 60000.
        /// </summary>
        public int TimeoutMs
        {
            get
            {
                return _TimeoutMs;
            }
            set
            {
                _TimeoutMs = Math.Clamp(value, 1000, 60000);
            }
        }

        /// <summary>
        /// Seconds after which Expo has forgotten a receipt, and a push without one is recorded as Unknown. Default 86400.
        /// Minimum 60, maximum 604800.
        /// </summary>
        public int ReceiptExpirySeconds
        {
            get
            {
                return _ReceiptExpirySeconds;
            }
            set
            {
                _ReceiptExpirySeconds = Math.Clamp(value, 60, 604800);
            }
        }

        #endregion

        #region Private-Members

        private string _BaseUrl = "https://exp.host";
        private int _ReceiptDelaySeconds = 900;
        private int _ReceiptBatchSize = 1000;
        private int _ReceiptIntervalSeconds = 60;
        private int _TimeoutMs = 10000;
        private int _ReceiptExpirySeconds = 86400;

        #endregion
    }
}

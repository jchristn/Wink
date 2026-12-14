namespace Wink.Relay.Core.Settings
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// REST listener settings. Changing these requires a restart.
    /// </summary>
    public class RestSettings
    {
        #region Public-Members

        /// <summary>
        /// Hostname or address to bind. Default "127.0.0.1". Use "*" or "0.0.0.0" to listen on all interfaces.
        /// </summary>
        public string Hostname
        {
            get
            {
                return _Hostname;
            }
            set
            {
                if (String.IsNullOrWhiteSpace(value)) throw new ArgumentNullException(nameof(Hostname));
                _Hostname = value;
            }
        }

        /// <summary>
        /// TCP port. Default 8900. Minimum 1, maximum 65535.
        /// </summary>
        public int Port
        {
            get
            {
                return _Port;
            }
            set
            {
                if (value < 1 || value > 65535) throw new ArgumentOutOfRangeException(nameof(Port), "Port must be between 1 and 65535.");
                _Port = value;
            }
        }

        /// <summary>
        /// Whether to use TLS. Default false.
        /// </summary>
        public bool Ssl { get; set; } = false;

        /// <summary>
        /// Maximum accepted request body size in bytes. Default 65536 (64 KB). Minimum 1024, maximum 1048576 (1 MB).
        /// A full batch of 50 notifications is well under 16 KB.
        /// </summary>
        public long MaxRequestBodyBytes
        {
            get
            {
                return _MaxRequestBodyBytes;
            }
            set
            {
                _MaxRequestBodyBytes = Math.Clamp(value, 1024L, 1048576L);
            }
        }

        /// <summary>
        /// Whether X-Forwarded-For is believed when it comes from one of <see cref="TrustedProxies"/>. Default false. The relay's
        /// Docker stack turns it on because Caddy is the declared proxy in front of it.
        /// </summary>
        public bool TrustForwardedHeaders { get; set; } = false;

        /// <summary>
        /// Host names or addresses of proxies whose X-Forwarded-For is believed when <see cref="TrustForwardedHeaders"/> is on.
        /// Default empty. Never null.
        /// </summary>
        public List<string> TrustedProxies
        {
            get
            {
                return _TrustedProxies;
            }
            set
            {
                _TrustedProxies = value ?? new List<string>();
            }
        }

        #endregion

        #region Private-Members

        private string _Hostname = "127.0.0.1";
        private int _Port = 8900;
        private long _MaxRequestBodyBytes = 65536L;
        private List<string> _TrustedProxies = new List<string>();

        #endregion
    }
}

namespace Wink.Relay.Core.Services
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Result of one receipts request to Expo.
    /// </summary>
    public class ReceiptResult
    {
        #region Public-Members

        /// <summary>
        /// HTTP status, or 0 when Expo could not be reached.
        /// </summary>
        public int StatusCode { get; set; } = 0;

        /// <summary>
        /// True when Expo answered 200.
        /// </summary>
        public bool Success { get; set; } = false;

        /// <summary>
        /// Why the request failed. Null on success.
        /// </summary>
        public string? Error { get; set; } = null;

        /// <summary>
        /// Receipts by ticket identifier. A ticket that Expo does not know is missing. Never null.
        /// </summary>
        public Dictionary<string, PushReceipt> Receipts
        {
            get
            {
                return _Receipts;
            }
            set
            {
                _Receipts = value ?? new Dictionary<string, PushReceipt>(StringComparer.Ordinal);
            }
        }

        #endregion

        #region Private-Members

        private Dictionary<string, PushReceipt> _Receipts = new Dictionary<string, PushReceipt>(StringComparer.Ordinal);

        #endregion
    }
}

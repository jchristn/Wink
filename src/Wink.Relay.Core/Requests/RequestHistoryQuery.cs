namespace Wink.Relay.Core.Requests
{
    using System;

    /// <summary>
    /// Paging and filters for request history.
    /// </summary>
    public class RequestHistoryQuery : EnumerationQuery
    {
        #region Public-Members

        /// <summary>
        /// Match the caller's identifier.
        /// </summary>
        public string? PrincipalId { get; set; } = null;

        /// <summary>
        /// Match the HTTP method.
        /// </summary>
        public string? Method { get; set; } = null;

        /// <summary>
        /// Match the exact status code.
        /// </summary>
        public int? StatusCode { get; set; } = null;

        /// <summary>
        /// Match successful or failed requests.
        /// </summary>
        public bool? IsSuccess { get; set; } = null;

        /// <summary>
        /// Match part of the path.
        /// </summary>
        public string? PathContains { get; set; } = null;

        /// <summary>
        /// Requests received at or after this time.
        /// </summary>
        public DateTime? FromUtc { get; set; } = null;

        /// <summary>
        /// Requests received before this time.
        /// </summary>
        public DateTime? ToUtc { get; set; } = null;

        #endregion
    }
}

namespace Wink.Relay.Sdk
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// The relay answered with an error, or could not be reached.
    /// </summary>
    public class RelayException : Exception
    {
        #region Public-Members

        /// <summary>
        /// HTTP status, or 0 when the relay could not be reached.
        /// </summary>
        public int StatusCode { get; }

        /// <summary>
        /// The relay's error code, such as AuthenticationFailed, ServerDisabled, NotFound, Conflict, or TooManyRequests.
        /// Null when the relay could not be reached or sent no error body.
        /// </summary>
        public string? Reason { get; }

        /// <summary>
        /// Validation errors, when there are any. Never null.
        /// </summary>
        public List<string> Details { get; }

        /// <summary>
        /// Seconds to wait before trying again, from Retry-After, or null.
        /// </summary>
        public int? RetryAfterSeconds { get; }

        /// <summary>
        /// Request identifier, for the relay log, or null.
        /// </summary>
        public string? RequestId { get; }

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="statusCode">HTTP status, or 0.</param>
        /// <param name="reason">Error code, or null.</param>
        /// <param name="message">Message.</param>
        /// <param name="details">Validation errors, or null.</param>
        /// <param name="retryAfterSeconds">Seconds from Retry-After, or null.</param>
        /// <param name="requestId">Request identifier, or null.</param>
        /// <param name="inner">Inner exception, or null.</param>
        public RelayException(int statusCode, string? reason, string message, List<string>? details = null, int? retryAfterSeconds = null, string? requestId = null, Exception? inner = null)
            : base(message, inner)
        {
            StatusCode = statusCode;
            Reason = reason;
            Details = details ?? new List<string>();
            RetryAfterSeconds = retryAfterSeconds;
            RequestId = requestId;
        }

        #endregion
    }
}

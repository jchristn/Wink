namespace Wink.Relay.Core.Exceptions
{
    using System;
    using Wink.Relay.Core.Enums;

    /// <summary>
    /// Ends a request with a specific status, error code, and message.
    /// </summary>
    public class RelayRequestException : Exception
    {
        #region Public-Members

        /// <summary>
        /// Error code.
        /// </summary>
        public ApiErrorEnum Error { get; }

        /// <summary>
        /// HTTP status.
        /// </summary>
        public int StatusCode { get; }

        /// <summary>
        /// Seconds the caller should wait before trying again, sent as Retry-After. Null for none.
        /// </summary>
        public int? RetryAfterSeconds { get; }

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="error">Error code.</param>
        /// <param name="statusCode">HTTP status.</param>
        /// <param name="message">Message for the caller.</param>
        /// <param name="retryAfterSeconds">Seconds to wait before trying again, or null.</param>
        public RelayRequestException(ApiErrorEnum error, int statusCode, string message, int? retryAfterSeconds = null) : base(message)
        {
            Error = error;
            StatusCode = statusCode;
            RetryAfterSeconds = retryAfterSeconds;
        }

        /// <summary>
        /// A record that does not exist, or that the caller may not know about.
        /// </summary>
        /// <param name="what">Kind of record.</param>
        /// <param name="id">Identifier.</param>
        /// <returns>Exception.</returns>
        public static RelayRequestException NotFound(string what, string id)
        {
            return new RelayRequestException(ApiErrorEnum.NotFound, 404, what + " '" + id + "' was not found.");
        }

        /// <summary>
        /// A request that conflicts with existing data.
        /// </summary>
        /// <param name="message">Message.</param>
        /// <returns>Exception.</returns>
        public static RelayRequestException Conflict(string message)
        {
            return new RelayRequestException(ApiErrorEnum.Conflict, 409, message);
        }

        /// <summary>
        /// A request refused by a rate limit.
        /// </summary>
        /// <param name="message">Message.</param>
        /// <param name="retryAfterSeconds">Seconds to wait.</param>
        /// <returns>Exception.</returns>
        public static RelayRequestException TooMany(string message, int retryAfterSeconds)
        {
            return new RelayRequestException(ApiErrorEnum.TooManyRequests, 429, message, Math.Max(1, retryAfterSeconds));
        }

        #endregion
    }
}

namespace Wink.Server.Classes
{
    using System;
    using Wink.Core.Enums;

    /// <summary>
    /// Ends a request with a specific status and message.
    /// </summary>
    public class ApiException : Exception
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

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="error">Error code.</param>
        /// <param name="statusCode">HTTP status.</param>
        /// <param name="message">Message for the caller.</param>
        public ApiException(ApiErrorEnum error, int statusCode, string message) : base(message)
        {
            Error = error;
            StatusCode = statusCode;
        }

        /// <summary>
        /// A record that does not exist, or that the caller may not know about.
        /// </summary>
        /// <param name="what">Kind of record.</param>
        /// <param name="id">Identifier.</param>
        /// <returns>Exception.</returns>
        public static ApiException NotFound(string what, string id)
        {
            return new ApiException(ApiErrorEnum.NotFound, 404, what + " '" + id + "' was not found.");
        }

        /// <summary>
        /// A request that conflicts with existing data.
        /// </summary>
        /// <param name="message">Message.</param>
        /// <returns>Exception.</returns>
        public static ApiException Conflict(string message)
        {
            return new ApiException(ApiErrorEnum.Conflict, 409, message);
        }

        /// <summary>
        /// A request that the caller may not make.
        /// </summary>
        /// <param name="message">Message.</param>
        /// <returns>Exception.</returns>
        public static ApiException Forbidden(string message)
        {
            return new ApiException(ApiErrorEnum.AuthorizationFailed, 403, message);
        }

        #endregion
    }
}

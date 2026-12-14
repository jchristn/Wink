namespace Wink.Relay.Core.Enums
{
    /// <summary>
    /// API error codes.
    /// </summary>
    public enum ApiErrorEnum
    {
        /// <summary>
        /// The request was malformed or failed validation.
        /// </summary>
        BadRequest,

        /// <summary>
        /// The request body could not be parsed.
        /// </summary>
        DeserializationError,

        /// <summary>
        /// No valid credential was supplied, or the signature did not match.
        /// </summary>
        AuthenticationFailed,

        /// <summary>
        /// The publisher disabled this server.
        /// </summary>
        ServerDisabled,

        /// <summary>
        /// The credential is not permitted to call the route.
        /// </summary>
        AuthorizationFailed,

        /// <summary>
        /// The resource does not exist.
        /// </summary>
        NotFound,

        /// <summary>
        /// The resource is in a state that does not allow the operation.
        /// </summary>
        Conflict,

        /// <summary>
        /// A rate limit was reached, or the access key is locked out.
        /// </summary>
        TooManyRequests,

        /// <summary>
        /// Expo's push service failed.
        /// </summary>
        BadGateway,

        /// <summary>
        /// The operation timed out.
        /// </summary>
        Timeout,

        /// <summary>
        /// An unexpected server error occurred.
        /// </summary>
        InternalError
    }
}

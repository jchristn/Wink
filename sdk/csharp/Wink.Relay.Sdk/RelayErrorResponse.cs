namespace Wink.Relay.Sdk
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Error body the relay sends with every status of 400 or more.
    /// </summary>
    public class RelayErrorResponse
    {
        /// <summary>
        /// Error code, such as AuthenticationFailed, ServerDisabled, NotFound, Conflict, or TooManyRequests.
        /// </summary>
        public string Error { get; set; } = String.Empty;

        /// <summary>
        /// HTTP status.
        /// </summary>
        public int StatusCode { get; set; } = 0;

        /// <summary>
        /// Message for people.
        /// </summary>
        public string Message { get; set; } = String.Empty;

        /// <summary>
        /// Validation errors, when there are any.
        /// </summary>
        public List<string>? Details { get; set; } = null;

        /// <summary>
        /// Request identifier, for the relay log.
        /// </summary>
        public string? RequestId { get; set; } = null;
    }
}

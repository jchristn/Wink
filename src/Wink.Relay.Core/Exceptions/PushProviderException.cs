namespace Wink.Relay.Core.Exceptions
{
    using System;

    /// <summary>
    /// Thrown when Expo's push service cannot be used at all, such as an invalid response body.
    /// </summary>
    public class PushProviderException : Exception
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="message">What went wrong.</param>
        public PushProviderException(string message) : base(message)
        {
        }

        /// <summary>
        /// Instantiate with an inner exception.
        /// </summary>
        /// <param name="message">What went wrong.</param>
        /// <param name="innerException">Cause.</param>
        public PushProviderException(string message, Exception innerException) : base(message, innerException)
        {
        }
    }
}

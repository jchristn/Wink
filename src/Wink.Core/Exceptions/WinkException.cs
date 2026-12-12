namespace Wink.Core.Exceptions
{
    using System;

    /// <summary>
    /// Base exception for Wink failures.
    /// </summary>
    public class WinkException : Exception
    {
        /// <summary>
        /// Instantiate the exception.
        /// </summary>
        /// <param name="message">Message describing the failure.</param>
        public WinkException(string message) : base(message)
        {
        }

        /// <summary>
        /// Instantiate the exception with an inner exception.
        /// </summary>
        /// <param name="message">Message describing the failure.</param>
        /// <param name="innerException">Exception that caused this one.</param>
        public WinkException(string message, Exception innerException) : base(message, innerException)
        {
        }
    }
}

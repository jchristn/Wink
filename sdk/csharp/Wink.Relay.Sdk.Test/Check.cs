namespace Wink.Relay.Sdk.Test
{
    using System;
    using System.Collections.Generic;
    using System.Threading.Tasks;

    /// <summary>
    /// Assertions.
    /// </summary>
    public static class Check
    {
        /// <summary>
        /// Fail unless a condition holds.
        /// </summary>
        /// <param name="condition">Condition.</param>
        /// <param name="message">What was checked.</param>
        /// <exception cref="InvalidOperationException">Thrown when the condition is false.</exception>
        public static void True(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("Check failed: " + message);
        }

        /// <summary>
        /// Fail unless two values are equal.
        /// </summary>
        /// <typeparam name="T">Type.</typeparam>
        /// <param name="expected">Expected.</param>
        /// <param name="actual">Actual.</param>
        /// <param name="what">What was checked.</param>
        /// <exception cref="InvalidOperationException">Thrown when they differ.</exception>
        public static void Equal<T>(T expected, T actual, string what)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                throw new InvalidOperationException("Check failed: " + what + ": expected '" + expected + "', got '" + actual + "'");
        }

        /// <summary>
        /// Expect a <see cref="RelayException"/>.
        /// </summary>
        /// <param name="action">Call.</param>
        /// <param name="status">Expected status.</param>
        /// <param name="reason">Expected reason, or null to skip.</param>
        /// <param name="what">What was called.</param>
        /// <returns>The exception.</returns>
        /// <exception cref="InvalidOperationException">Thrown when the call does not fail that way.</exception>
        public static async Task<RelayException> FailsAsync(Func<Task> action, int status, string? reason, string what)
        {
            try
            {
                await action().ConfigureAwait(false);
            }
            catch (RelayException ex)
            {
                Equal(status, ex.StatusCode, what + " status (" + ex.Message + ")");
                if (reason != null) Equal(reason, ex.Reason, what + " reason");
                return ex;
            }

            throw new InvalidOperationException("Check failed: " + what + " did not throw RelayException");
        }
    }
}

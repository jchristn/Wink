namespace Test.Relay.Benchmark
{
    using System;

    /// <summary>
    /// Thrown when the command line is not valid. Program prints the usage and exits with <see cref="ExitCodes.Usage"/>.
    /// </summary>
    public class UsageException : Exception
    {
        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="message">What is wrong with the command line.</param>
        public UsageException(string message) : base(message)
        {
        }
    }
}

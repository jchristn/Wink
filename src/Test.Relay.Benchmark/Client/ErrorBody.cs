namespace Test.Relay.Benchmark.Client
{
    using System;

    /// <summary>
    /// The relay's error body.
    /// </summary>
    public class ErrorBody
    {
        /// <summary>
        /// Error name.
        /// </summary>
        public string Error { get; set; } = String.Empty;

        /// <summary>
        /// HTTP status.
        /// </summary>
        public int StatusCode { get; set; } = 0;

        /// <summary>
        /// What went wrong.
        /// </summary>
        public string Message { get; set; } = String.Empty;
    }
}

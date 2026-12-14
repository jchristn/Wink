namespace Test.Relay.Benchmark.Client
{
    /// <summary>
    /// One call to the relay as the client saw it.
    /// </summary>
    /// <typeparam name="T">Type of the parsed body.</typeparam>
    public class RelayCall<T> where T : class
    {
        /// <summary>
        /// HTTP status, or 0 when no answer arrived.
        /// </summary>
        public int StatusCode { get; set; } = 0;

        /// <summary>
        /// Parsed body of a 2xx answer, or null.
        /// </summary>
        public T? Value { get; set; } = null;

        /// <summary>
        /// Raw body.
        /// </summary>
        public string Body { get; set; } = string.Empty;

        /// <summary>
        /// Whether the body is a JSON object or array.
        /// </summary>
        public bool BodyIsJson { get; set; } = false;

        /// <summary>
        /// Milliseconds from sending to the end of the body.
        /// </summary>
        public double ElapsedMs { get; set; } = 0;

        /// <summary>
        /// Transport error when no answer arrived, or a parse error.
        /// </summary>
        public string? Error { get; set; } = null;

        /// <summary>
        /// Status of the first request of a replay pair (ReusedNonce), or null.
        /// </summary>
        public int? PriorStatusCode { get; set; } = null;

        /// <summary>
        /// Whether the call got a 2xx answer with a parsed body.
        /// </summary>
        public bool Ok
        {
            get
            {
                return StatusCode >= 200 && StatusCode < 300 && Value != null;
            }
        }
    }
}

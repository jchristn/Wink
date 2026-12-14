namespace Wink.Relay.Sdk
{
    /// <summary>
    /// A successful answer: its status and its body.
    /// </summary>
    /// <typeparam name="T">Body type.</typeparam>
    internal class RelayResponse<T> where T : class
    {
        /// <summary>
        /// HTTP status.
        /// </summary>
        public int StatusCode { get; set; } = 200;

        /// <summary>
        /// Body, or null when there is none.
        /// </summary>
        public T? Value { get; set; } = null;
    }
}

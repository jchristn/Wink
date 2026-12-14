namespace Wink.Relay.Core.Requests
{
    /// <summary>
    /// Body of PUT /api/v1/servers/{id}, for the publisher.
    /// </summary>
    public class ServerUpdateRequest
    {
        /// <summary>
        /// False disables the server at once: every request it signs answers 401 with the error ServerDisabled.
        /// </summary>
        public bool Active { get; set; } = true;

        /// <summary>
        /// Why the server was disabled. At most 512 characters. Cleared when the server is enabled.
        /// </summary>
        public string? DisabledReason { get; set; } = null;
    }
}

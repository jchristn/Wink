namespace Wink.Relay.Core.Requests
{
    using Wink.Relay.Core.Enums;

    /// <summary>
    /// Paging and filters for push records.
    /// </summary>
    public class PushQuery : EnumerationQuery
    {
        /// <summary>
        /// Only pushes from this server.
        /// </summary>
        public string? ServerId { get; set; } = null;

        /// <summary>
        /// Only pushes to this device.
        /// </summary>
        public string? DeviceId { get; set; } = null;

        /// <summary>
        /// Only pushes with this outcome.
        /// </summary>
        public PushOutcomeEnum? Outcome { get; set; } = null;
    }
}

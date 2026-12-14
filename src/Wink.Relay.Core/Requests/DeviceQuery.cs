namespace Wink.Relay.Core.Requests
{
    using System.Text.Json.Serialization;
    using Wink.Relay.Core.Enums;

    /// <summary>
    /// Paging and filters for a server's devices.
    /// </summary>
    public class DeviceQuery : EnumerationQuery
    {
        /// <summary>
        /// Only devices of this platform. Null for all.
        /// </summary>
        public PlatformEnum? Platform { get; set; } = null;

        /// <summary>
        /// Only active (true) or gone (false) devices. Null for both.
        /// </summary>
        public bool? Active { get; set; } = null;

        /// <summary>
        /// Server whose devices are listed. Set by the relay from the signed request, never by the caller.
        /// </summary>
        [JsonIgnore]
        public string? ServerId { get; set; } = null;
    }
}

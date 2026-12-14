namespace Wink.Relay.Core.Responses
{
    using Wink.Relay.Core.Models;

    /// <summary>
    /// A server with its counts, for the publisher. Answer to GET /api/v1/servers/{id}.
    /// </summary>
    public class ServerDetails
    {
        /// <summary>
        /// The server, without secrets.
        /// </summary>
        public RegisteredServer Server { get; set; } = new RegisteredServer();

        /// <summary>
        /// Devices registered, active or not.
        /// </summary>
        public long DeviceCount { get; set; } = 0;

        /// <summary>
        /// Devices that can receive alerts.
        /// </summary>
        public long ActiveDeviceCount { get; set; } = 0;

        /// <summary>
        /// Pushes in the last 24 hours.
        /// </summary>
        public long PushesLast24Hours { get; set; } = 0;

        /// <summary>
        /// Pushes in the last hour, the window of Limits.PushesPerServerPerHour.
        /// </summary>
        public long PushesLastHour { get; set; } = 0;
    }
}

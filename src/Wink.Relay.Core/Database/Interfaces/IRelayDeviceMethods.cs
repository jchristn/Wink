namespace Wink.Relay.Core.Database.Interfaces
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Relay.Core.Models;
    using Wink.Relay.Core.Requests;

    /// <summary>
    /// Storage methods for devices. Every read on behalf of a server takes the server's identifier, so that one server can
    /// never reach another's device.
    /// </summary>
    public interface IRelayDeviceMethods : IEntityMethods<RelayDevice, DeviceQuery>
    {
        /// <summary>
        /// Read one of a server's devices.
        /// </summary>
        /// <param name="serverId">Server identifier.</param>
        /// <param name="id">Device identifier.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Device, or null when it does not exist or belongs to another server.</returns>
        Task<RelayDevice?> ReadForServerAsync(string serverId, string id, CancellationToken token = default);

        /// <summary>
        /// Read one of a server's devices by the hash of its push token.
        /// </summary>
        /// <param name="serverId">Server identifier.</param>
        /// <param name="tokenHash">Token hash.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Device, or null.</returns>
        Task<RelayDevice?> ReadByTokenHashAsync(string serverId, string tokenHash, CancellationToken token = default);

        /// <summary>
        /// Count a server's devices.
        /// </summary>
        /// <param name="serverId">Server identifier.</param>
        /// <param name="active">True for active devices only, false for inactive only, null for all.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Count.</returns>
        Task<long> CountForServerAsync(string serverId, bool? active, CancellationToken token = default);

        /// <summary>
        /// The server's inactive device that changed longest ago, to make room for a new one.
        /// </summary>
        /// <param name="serverId">Server identifier.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Device, or null when every device is active.</returns>
        Task<RelayDevice?> ReadOldestInactiveAsync(string serverId, CancellationToken token = default);

        /// <summary>
        /// Count active devices by platform, for the gauge.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Count per platform name.</returns>
        Task<Dictionary<string, long>> CountActiveByPlatformAsync(CancellationToken token = default);

        /// <summary>
        /// Mark a device inactive because its token is no longer valid.
        /// </summary>
        /// <param name="id">Device identifier.</param>
        /// <param name="reason">Why.</param>
        /// <param name="whenUtc">When it was learned.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>True when a device changed.</returns>
        Task<bool> SetInactiveAsync(string id, string reason, DateTime whenUtc, CancellationToken token = default);
    }
}

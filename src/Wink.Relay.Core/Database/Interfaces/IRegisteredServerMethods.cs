namespace Wink.Relay.Core.Database.Interfaces
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Relay.Core.Models;
    using Wink.Relay.Core.Requests;

    /// <summary>
    /// Storage methods for registered servers. Deleting a server deletes its devices.
    /// </summary>
    public interface IRegisteredServerMethods : IEntityMethods<RegisteredServer, ServerQuery>
    {
        /// <summary>
        /// Read a server by its access key.
        /// </summary>
        /// <param name="accessKey">Access key.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Server, or null.</returns>
        Task<RegisteredServer?> ReadByAccessKeyAsync(string accessKey, CancellationToken token = default);

        /// <summary>
        /// Record a signed request.
        /// </summary>
        /// <param name="id">Server identifier.</param>
        /// <param name="usedUtc">Time of the request.</param>
        /// <param name="sourceIp">Caller address.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task SetLastUsedAsync(string id, DateTime usedUtc, string? sourceIp, CancellationToken token = default);
    }
}

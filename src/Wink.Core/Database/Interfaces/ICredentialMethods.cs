namespace Wink.Core.Database.Interfaces
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Models;
    using Wink.Core.Requests;

    /// <summary>
    /// Storage methods for credentials.
    /// </summary>
    public interface ICredentialMethods : IEntityMethods<Credential, CredentialQuery>
    {
        /// <summary>
        /// Read a credential by access key.
        /// </summary>
        /// <param name="accessKey">Access key.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Credential or null.</returns>
        Task<Credential?> ReadByAccessKeyAsync(string accessKey, CancellationToken token = default);

        /// <summary>
        /// Record that a credential was used.
        /// </summary>
        /// <param name="id">Credential identifier.</param>
        /// <param name="lastUsedUtc">Time of use.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task SetLastUsedAsync(string id, DateTime lastUsedUtc, CancellationToken token = default);
    }
}

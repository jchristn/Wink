namespace Wink.Relay.Core.Database.Interfaces
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Nonces of signed requests, kept for the clock skew window so that a request cannot be replayed.
    /// </summary>
    public interface INonceMethods
    {
        /// <summary>
        /// Remember a nonce for an access key.
        /// </summary>
        /// <param name="accessKey">Access key.</param>
        /// <param name="nonce">Nonce.</param>
        /// <param name="expiresUtc">When it may be forgotten.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>False when the access key already used the nonce.</returns>
        Task<bool> TryAddAsync(string accessKey, string nonce, DateTime expiresUtc, CancellationToken token = default);

        /// <summary>
        /// Forget nonces that have expired.
        /// </summary>
        /// <param name="nowUtc">Current time.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Nonces removed.</returns>
        Task<int> PruneAsync(DateTime nowUtc, CancellationToken token = default);
    }
}

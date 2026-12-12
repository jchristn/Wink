namespace Wink.Core.Database.Interfaces
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Models;
    using Wink.Core.Requests;

    /// <summary>
    /// Storage methods for sessions.
    /// </summary>
    public interface IAuthSessionMethods : IEntityMethods<AuthSession, AuthSessionQuery>
    {
        /// <summary>
        /// Record that a session was used.
        /// </summary>
        /// <param name="id">Session identifier.</param>
        /// <param name="lastUsedUtc">Time of use.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task SetLastUsedAsync(string id, DateTime lastUsedUtc, CancellationToken token = default);

        /// <summary>
        /// Revoke a session.
        /// </summary>
        /// <param name="id">Session identifier.</param>
        /// <param name="reason">Why.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task RevokeAsync(string id, string reason, CancellationToken token = default);

        /// <summary>
        /// Revoke every session of a user.
        /// </summary>
        /// <param name="userId">User identifier.</param>
        /// <param name="reason">Why.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task RevokeForUserAsync(string userId, string reason, CancellationToken token = default);

        /// <summary>
        /// Delete sessions that expired before a time.
        /// </summary>
        /// <param name="expiredBeforeUtc">Cutoff.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Sessions deleted.</returns>
        Task<int> PruneAsync(DateTime expiredBeforeUtc, CancellationToken token = default);
    }
}

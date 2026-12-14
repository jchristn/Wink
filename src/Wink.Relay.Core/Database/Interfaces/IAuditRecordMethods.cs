namespace Wink.Relay.Core.Database.Interfaces
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Relay.Core.Models;
    using Wink.Relay.Core.Requests;

    /// <summary>
    /// Storage methods for audit records.
    /// </summary>
    public interface IAuditRecordMethods : IEntityMethods<AuditRecord, AuditRecordQuery>
    {
        /// <summary>
        /// Delete audit records created before a time.
        /// </summary>
        /// <param name="createdBeforeUtc">Cutoff.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Records deleted.</returns>
        Task<int> PruneAsync(DateTime createdBeforeUtc, CancellationToken token = default);
    }
}

namespace Wink.Core.Database.Interfaces
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Models;
    using Wink.Core.Requests;

    /// <summary>
    /// Storage methods for auditrecords.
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

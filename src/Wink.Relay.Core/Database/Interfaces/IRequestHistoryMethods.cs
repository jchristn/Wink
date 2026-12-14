namespace Wink.Relay.Core.Database.Interfaces
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Relay.Core.Models;
    using Wink.Relay.Core.Requests;
    using Wink.Relay.Core.Responses;

    /// <summary>
    /// Storage methods for request history.
    /// </summary>
    public interface IRequestHistoryMethods : IEntityMethods<RequestHistoryEntry, RequestHistoryQuery>
    {
        /// <summary>
        /// Count requests per time bucket. Every bucket in the range is present.
        /// </summary>
        /// <param name="query">Filters. The range defaults to the last 24 hours.</param>
        /// <param name="bucketMinutes">Bucket width in minutes.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Summary.</returns>
        Task<RequestHistorySummary> SummarizeAsync(RequestHistoryQuery query, int bucketMinutes, CancellationToken token = default);

        /// <summary>
        /// Delete every entry that matches a query.
        /// </summary>
        /// <param name="query">Filters.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Entries deleted.</returns>
        Task<int> DeleteManyAsync(RequestHistoryQuery query, CancellationToken token = default);

        /// <summary>
        /// Delete entries created before a time.
        /// </summary>
        /// <param name="createdBeforeUtc">Cutoff.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Entries deleted.</returns>
        Task<int> PruneAsync(DateTime createdBeforeUtc, CancellationToken token = default);
    }
}

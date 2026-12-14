namespace Wink.Relay.Core.Database.Interfaces
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Relay.Core.Enums;
    using Wink.Relay.Core.Models;
    using Wink.Relay.Core.Requests;

    /// <summary>
    /// Storage methods for push records.
    /// </summary>
    public interface IPushRecordMethods : IEntityMethods<PushRecord, PushQuery>
    {
        /// <summary>
        /// Store several records in one transaction.
        /// </summary>
        /// <param name="records">Records.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task CreateManyAsync(IEnumerable<PushRecord> records, CancellationToken token = default);

        /// <summary>
        /// Accepted pushes with a ticket and no receipt yet, created before a time, oldest first.
        /// </summary>
        /// <param name="createdBeforeUtc">Only pushes older than this.</param>
        /// <param name="maxResults">Most records to return.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Records.</returns>
        Task<List<PushRecord>> ReadAwaitingReceiptAsync(DateTime createdBeforeUtc, int maxResults, CancellationToken token = default);

        /// <summary>
        /// Record what a receipt said.
        /// </summary>
        /// <param name="id">Push identifier.</param>
        /// <param name="outcome">Outcome.</param>
        /// <param name="reason">Expo's error, or null.</param>
        /// <param name="checkedUtc">When the receipt was read.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task SetReceiptAsync(string id, PushOutcomeEnum outcome, string? reason, DateTime checkedUtc, CancellationToken token = default);

        /// <summary>
        /// Pushes created since a time, for seeding the rate limits when the relay starts.
        /// </summary>
        /// <param name="sinceUtc">Start.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Records.</returns>
        Task<List<PushRecord>> ReadSinceAsync(DateTime sinceUtc, CancellationToken token = default);

        /// <summary>
        /// Count a server's pushes since a time.
        /// </summary>
        /// <param name="serverId">Server identifier.</param>
        /// <param name="sinceUtc">Start.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Count.</returns>
        Task<long> CountForServerSinceAsync(string serverId, DateTime sinceUtc, CancellationToken token = default);

        /// <summary>
        /// Delete records created before a time.
        /// </summary>
        /// <param name="createdBeforeUtc">Cutoff.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Records deleted.</returns>
        Task<int> PruneAsync(DateTime createdBeforeUtc, CancellationToken token = default);
    }
}

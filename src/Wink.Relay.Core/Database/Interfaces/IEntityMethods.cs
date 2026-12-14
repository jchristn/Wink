namespace Wink.Relay.Core.Database.Interfaces
{
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Relay.Core.Requests;
    using Wink.Relay.Core.Responses;

    /// <summary>
    /// Storage methods every record type has.
    /// </summary>
    /// <typeparam name="T">Record type.</typeparam>
    /// <typeparam name="TQuery">Query type.</typeparam>
    public interface IEntityMethods<T, TQuery> where T : class where TQuery : EnumerationQuery
    {
        /// <summary>
        /// Create a record.
        /// </summary>
        /// <param name="record">Record.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The record.</returns>
        Task<T> CreateAsync(T record, CancellationToken token = default);

        /// <summary>
        /// Read a record.
        /// </summary>
        /// <param name="id">Record identifier.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The record, or null when it does not exist.</returns>
        Task<T?> ReadAsync(string id, CancellationToken token = default);

        /// <summary>
        /// Update every column of a record.
        /// </summary>
        /// <param name="record">Record.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The record.</returns>
        Task<T> UpdateAsync(T record, CancellationToken token = default);

        /// <summary>
        /// Delete a record and everything that belongs to it.
        /// </summary>
        /// <param name="id">Record identifier.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>True when a record was deleted.</returns>
        Task<bool> DeleteAsync(string id, CancellationToken token = default);

        /// <summary>
        /// Read one page of records.
        /// </summary>
        /// <param name="query">Paging and filters.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page.</returns>
        Task<EnumerationResult<T>> EnumerateAsync(TQuery query, CancellationToken token = default);

        /// <summary>
        /// Count the records that match a query.
        /// </summary>
        /// <param name="query">Filters.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Count.</returns>
        Task<long> CountAsync(TQuery query, CancellationToken token = default);
    }
}

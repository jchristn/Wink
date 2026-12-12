namespace Wink.Core.Database.Interfaces
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Models;
    using Wink.Core.Requests;
    using Wink.Core.Responses;

    /// <summary>
    /// Storage methods for events.
    /// </summary>
    public interface ICameraEventMethods : IEntityMethods<CameraEvent, CameraEventQuery>
    {
        /// <summary>
        /// Set the end and peak score of an event.
        /// </summary>
        /// <param name="id">Event identifier.</param>
        /// <param name="endUtc">End, or null while the event continues.</param>
        /// <param name="score">Peak score.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task SetEndAsync(string id, DateTime? endUtc, double score, CancellationToken token = default);

        /// <summary>
        /// Set the snapshot path of an event.
        /// </summary>
        /// <param name="id">Event identifier.</param>
        /// <param name="path">Path relative to the storage directory.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task SetSnapshotAsync(string id, string path, CancellationToken token = default);

        /// <summary>
        /// Set the AI description of an event.
        /// </summary>
        /// <param name="id">Event identifier.</param>
        /// <param name="summary">Description.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task SetSummaryAsync(string id, string summary, CancellationToken token = default);

        /// <summary>
        /// Mark an event as reviewed, or not.
        /// </summary>
        /// <param name="id">Event identifier.</param>
        /// <param name="acknowledged">New value.</param>
        /// <param name="by">Who reviewed the event.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task SetAcknowledgedAsync(string id, bool acknowledged, string? by, CancellationToken token = default);

        /// <summary>
        /// End every motion event left open by a previous run.
        /// </summary>
        /// <param name="endUtc">End time to store.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Events changed.</returns>
        Task<int> CloseOpenAsync(DateTime endUtc, CancellationToken token = default);

        /// <summary>
        /// Count events per time bucket. Every bucket in the range is present.
        /// </summary>
        /// <param name="query">Filters. The range defaults to the last 24 hours.</param>
        /// <param name="bucketMinutes">Bucket width in minutes.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Summary.</returns>
        Task<EventSummary> SummarizeAsync(CameraEventQuery query, int bucketMinutes, CancellationToken token = default);

        /// <summary>
        /// Check whether a camera had motion at any point in a time range.
        /// </summary>
        /// <param name="cameraId">Camera identifier.</param>
        /// <param name="fromUtc">Start of the range.</param>
        /// <param name="toUtc">End of the range.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>True when a motion event overlaps the range.</returns>
        Task<bool> HasMotionAsync(string cameraId, DateTime fromUtc, DateTime toUtc, CancellationToken token = default);
    }
}

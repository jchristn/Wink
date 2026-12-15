namespace Wink.Core.Database.Interfaces
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Enums;
    using Wink.Core.Models;
    using Wink.Core.Requests;
    using Wink.Core.Responses;

    /// <summary>
    /// Storage methods for alert channels.
    /// </summary>
    public interface INotificationChannelMethods : IEntityMethods<NotificationChannel, NotificationChannelQuery>
    {
        /// <summary>
        /// Read one page of the channel's chosen cameras.
        /// </summary>
        /// <param name="channelId">Channel identifier.</param>
        /// <param name="query">Paging. Name orderings sort by camera name, creation orderings by when the camera was added.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page.</returns>
        Task<EnumerationResult<NotificationCamera>> EnumerateCamerasAsync(string channelId, EnumerationQuery query, CancellationToken token = default);

        /// <summary>
        /// Replace the channel's chosen cameras.
        /// </summary>
        /// <param name="channelId">Channel identifier.</param>
        /// <param name="cameraIds">Camera identifiers, at most 1000.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task SetCamerasAsync(string channelId, IEnumerable<string> cameraIds, CancellationToken token = default);

        /// <summary>
        /// Record the result of an alert without touching the channel's other columns.
        /// </summary>
        /// <param name="id">Channel identifier.</param>
        /// <param name="delivered">True when the alert was delivered.</param>
        /// <param name="failure">Why it failed, when it did.</param>
        /// <param name="reason">Why it failed, for apps, when it did.</param>
        /// <param name="whenUtc">Time of the result.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task SetResultAsync(string id, bool delivered, string? failure, NotificationReasonEnum? reason, DateTime whenUtc, CancellationToken token = default);
    }
}

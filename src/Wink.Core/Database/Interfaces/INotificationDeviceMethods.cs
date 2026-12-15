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
    /// Storage methods for phones that get alerts.
    /// </summary>
    public interface INotificationDeviceMethods : IEntityMethods<NotificationDevice, NotificationDeviceQuery>
    {
        /// <summary>
        /// Read a phone by the hash of its push token.
        /// </summary>
        /// <param name="pushTokenHash">SHA-256 of the push token in hexadecimal.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Phone or null.</returns>
        Task<NotificationDevice?> ReadByTokenHashAsync(string pushTokenHash, CancellationToken token = default);

        /// <summary>
        /// Read one page of the phone's chosen cameras.
        /// </summary>
        /// <param name="deviceId">Phone identifier.</param>
        /// <param name="query">Paging. Name orderings sort by camera name, creation orderings by when the camera was added.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page.</returns>
        Task<EnumerationResult<NotificationCamera>> EnumerateCamerasAsync(string deviceId, EnumerationQuery query, CancellationToken token = default);

        /// <summary>
        /// Replace the phone's chosen cameras.
        /// </summary>
        /// <param name="deviceId">Phone identifier.</param>
        /// <param name="cameraIds">Camera identifiers, at most 1000.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task SetCamerasAsync(string deviceId, IEnumerable<string> cameraIds, CancellationToken token = default);

        /// <summary>
        /// Record the result of an alert without touching the phone's other columns.
        /// </summary>
        /// <param name="id">Phone identifier.</param>
        /// <param name="delivered">True when the alert reached the phone.</param>
        /// <param name="failure">Why it failed, when it did.</param>
        /// <param name="reason">Why it failed, for apps, when it did.</param>
        /// <param name="whenUtc">Time of the result.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task SetResultAsync(string id, bool delivered, string? failure, NotificationReasonEnum? reason, DateTime whenUtc, CancellationToken token = default);

        /// <summary>
        /// Stop alerts to a phone.
        /// </summary>
        /// <param name="id">Phone identifier.</param>
        /// <param name="reason">Why.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task SetInactiveAsync(string id, NotificationInactiveReasonEnum reason, CancellationToken token = default);

        /// <summary>
        /// Store or clear a phone's identifier at the relay without touching its other columns.
        /// </summary>
        /// <param name="id">Phone identifier.</param>
        /// <param name="relayDeviceId">Identifier at the relay, or null when the relay no longer knows the phone.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task SetRelayDeviceIdAsync(string id, string? relayDeviceId, CancellationToken token = default);

        /// <summary>
        /// Clear every phone's identifier at the relay, as when this server leaves the relay.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Phones changed.</returns>
        Task<int> ClearRelayDeviceIdsAsync(CancellationToken token = default);
    }
}

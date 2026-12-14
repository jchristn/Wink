namespace Wink.Core.Database.Interfaces
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Models;
    using Wink.Core.Requests;

    /// <summary>
    /// Storage methods for alerts sent.
    /// </summary>
    public interface INotificationDeliveryMethods : IEntityMethods<NotificationDelivery, NotificationDeliveryQuery>
    {
        /// <summary>
        /// Delete alerts sent before a time.
        /// </summary>
        /// <param name="createdBeforeUtc">Cutoff.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Records deleted.</returns>
        Task<int> PruneAsync(DateTime createdBeforeUtc, CancellationToken token = default);
    }
}

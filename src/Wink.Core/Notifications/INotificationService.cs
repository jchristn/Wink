namespace Wink.Core.Notifications
{
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Enums;
    using Wink.Core.Models;

    /// <summary>
    /// Decides whether a camera event becomes an alert, and to whom, and sends it.
    /// </summary>
    public interface INotificationService
    {
        /// <summary>
        /// Queue a camera event for alerts. Returns at once; the event is sent in the background.
        /// </summary>
        /// <param name="camera">Camera.</param>
        /// <param name="cameraEvent">Event.</param>
        /// <returns>True when queued; false when alerts are off or the event never alerts.</returns>
        bool Enqueue(Camera camera, CameraEvent cameraEvent);

        /// <summary>
        /// Send a test alert to one phone or channel at once, ignoring cooldown, quiet hours, and pause.
        /// </summary>
        /// <param name="targetType">Phone or channel.</param>
        /// <param name="id">Identifier.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The delivery, or null when the phone or channel does not exist.</returns>
        Task<NotificationDelivery?> SendTestAsync(NotificationTargetTypeEnum targetType, string id, CancellationToken token = default);
    }
}

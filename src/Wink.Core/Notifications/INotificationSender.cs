namespace Wink.Core.Notifications
{
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Enums;

    /// <summary>
    /// Delivers alerts one way: the relay, ntfy, or a webhook.
    /// Implementations must be safe for concurrent use and should not throw for delivery failures; they return a result.
    /// </summary>
    public interface INotificationSender
    {
        /// <summary>
        /// What this sender delivers through.
        /// </summary>
        NotificationSenderTypeEnum Sender { get; }

        /// <summary>
        /// Send one alert to one phone or channel. One attempt: the caller retries temporary failures.
        /// </summary>
        /// <param name="message">What happened.</param>
        /// <param name="target">Where it goes.</param>
        /// <param name="token">Cancellation token, cancelled when the attempt times out.</param>
        /// <returns>Result.</returns>
        Task<NotificationSendResult> SendAsync(NotificationMessage message, NotificationTarget target, CancellationToken token);
    }
}

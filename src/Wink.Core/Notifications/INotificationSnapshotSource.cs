namespace Wink.Core.Notifications
{
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Reads the picture of an event for an alert, waiting a little while it is being taken.
    /// </summary>
    public interface INotificationSnapshotSource
    {
        /// <summary>
        /// Read the JPEG of an event.
        /// </summary>
        /// <param name="eventId">Event identifier.</param>
        /// <param name="waitSeconds">Seconds to wait for the picture, 0 to 30.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>JPEG bytes, or null when there is no picture in time.</returns>
        Task<byte[]?> ReadSnapshotAsync(string eventId, int waitSeconds, CancellationToken token);
    }
}

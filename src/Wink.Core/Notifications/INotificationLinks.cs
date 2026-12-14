namespace Wink.Core.Notifications
{
    using System;

    /// <summary>
    /// Links in ntfy and webhook alerts: to the event in the dashboard, and to its picture.
    /// </summary>
    public interface INotificationLinks
    {
        /// <summary>
        /// Address of the event in the dashboard.
        /// </summary>
        /// <param name="cameraId">Camera identifier, or null for a test alert.</param>
        /// <param name="eventId">Event identifier, or null for a test alert.</param>
        /// <param name="startUtc">When the event started.</param>
        /// <returns>Absolute URL, or null when Notifications.PublicUrl is not set.</returns>
        string? DashboardUrl(string? cameraId, string? eventId, DateTime startUtc);

        /// <summary>
        /// A link to the picture of an event that works without signing in, for a limited time.
        /// </summary>
        /// <param name="cameraId">Camera identifier.</param>
        /// <param name="eventId">Event identifier.</param>
        /// <param name="minutes">Minutes the link works.</param>
        /// <returns>Absolute URL, or null when Notifications.PublicUrl is not set.</returns>
        string? SnapshotUrl(string cameraId, string eventId, int minutes);
    }
}

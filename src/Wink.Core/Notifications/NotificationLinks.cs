namespace Wink.Core.Notifications
{
    using System;
    using System.Globalization;
    using Wink.Core.Settings;

    /// <summary>
    /// Builds alert links from Notifications.PublicUrl. The picture link comes from a function that the server supplies,
    /// because only the server can make media links.
    /// Thread safety: safe for concurrent use.
    /// </summary>
    public class NotificationLinks : INotificationLinks
    {
        #region Private-Members

        private readonly Func<WinkSettings> _Settings;
        private readonly Func<string, string, int, string?>? _SnapshotPath;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="settings">Current settings.</param>
        /// <param name="snapshotPath">Makes the path of a picture link from a camera, an event, and minutes, or null for none.</param>
        /// <exception cref="ArgumentNullException">Thrown when settings is null.</exception>
        public NotificationLinks(Func<WinkSettings> settings, Func<string, string, int, string?>? snapshotPath = null)
        {
            _Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _SnapshotPath = snapshotPath;
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public string? DashboardUrl(string? cameraId, string? eventId, DateTime startUtc)
        {
            string? root = _Settings().Notifications.PublicUrl;
            if (root == null) return null;
            if (cameraId == null || eventId == null) return root + "/dashboard/events";
            return root + "/dashboard/footage?camera=" + Uri.EscapeDataString(cameraId)
                + "&at=" + Uri.EscapeDataString(startUtc.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture))
                + "&event=" + Uri.EscapeDataString(eventId);
        }

        /// <inheritdoc />
        public string? SnapshotUrl(string cameraId, string eventId, int minutes)
        {
            string? root = _Settings().Notifications.PublicUrl;
            if (root == null || _SnapshotPath == null) return null;
            string? path = _SnapshotPath(cameraId, eventId, minutes);
            return path == null ? null : root + path;
        }

        #endregion
    }
}

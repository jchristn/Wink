namespace Wink.Core.Notifications
{
    using System;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Cameras;
    using Wink.Core.Database;
    using Wink.Core.Models;

    /// <summary>
    /// Reads event pictures from the media folder, checking the event a few times a second until its picture is stored.
    /// Thread safety: safe for concurrent use.
    /// </summary>
    public class NotificationSnapshotSource : INotificationSnapshotSource
    {
        #region Public-Members

        /// <summary>
        /// Milliseconds between checks, 50 to 5000. Default 250.
        /// </summary>
        public int PollMs
        {
            get
            {
                return _PollMs;
            }
            set
            {
                _PollMs = Math.Clamp(value, 50, 5000);
            }
        }

        #endregion

        #region Private-Members

        private readonly DatabaseDriverBase _Database;
        private readonly MediaStorage _Storage;
        private int _PollMs = 250;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="storage">Media folder.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
        public NotificationSnapshotSource(DatabaseDriverBase database, MediaStorage storage)
        {
            _Database = database ?? throw new ArgumentNullException(nameof(database));
            _Storage = storage ?? throw new ArgumentNullException(nameof(storage));
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public async Task<byte[]?> ReadSnapshotAsync(string eventId, int waitSeconds, CancellationToken token)
        {
            if (String.IsNullOrWhiteSpace(eventId)) return null;
            DateTime deadline = DateTime.UtcNow.AddSeconds(Math.Clamp(waitSeconds, 0, 30));
            while (true)
            {
                token.ThrowIfCancellationRequested();
                CameraEvent? cameraEvent = await _Database.Events.ReadAsync(eventId, token).ConfigureAwait(false);
                if (cameraEvent == null) return null;
                if (cameraEvent.SnapshotPath != null)
                {
                    string file = _Storage.Resolve(cameraEvent.SnapshotPath);
                    if (File.Exists(file)) return await File.ReadAllBytesAsync(file, token).ConfigureAwait(false);
                }

                if (DateTime.UtcNow >= deadline) return null;
                await Task.Delay(_PollMs, token).ConfigureAwait(false);
            }
        }

        #endregion
    }
}

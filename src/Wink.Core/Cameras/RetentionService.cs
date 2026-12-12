namespace Wink.Core.Cameras
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Wink.Core.Database;
    using Wink.Core.Enums;
    using Wink.Core.Models;
    using Wink.Core.Observability;
    using Wink.Core.Requests;
    using Wink.Core.Responses;
    using Wink.Core.Settings;

    /// <summary>
    /// Removes recordings and events past their retention, and the oldest recordings when storage runs short. Protected recordings are never removed.
    /// </summary>
    public class RetentionService
    {
        #region Private-Members

        private const long _Gigabyte = 1024L * 1024L * 1024L;
        private const int _BatchSize = 500;

        private readonly DatabaseDriverBase _Database;
        private readonly MediaStorage _Storage;
        private readonly Func<WinkSettings> _Settings;
        private readonly LoggingModule _Logging;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="storage">Media directory.</param>
        /// <param name="settings">Current settings.</param>
        /// <param name="logging">Log.</param>
        public RetentionService(DatabaseDriverBase database, MediaStorage storage, Func<WinkSettings> settings, LoggingModule logging)
        {
            _Database = database ?? throw new ArgumentNullException(nameof(database));
            _Storage = storage ?? throw new ArgumentNullException(nameof(storage));
            _Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _Logging = logging ?? throw new ArgumentNullException(nameof(logging));
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Remove what is past its retention or over the storage limits.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Recordings removed.</returns>
        public async Task<int> RunAsync(CancellationToken token = default)
        {
            int expired = 0;
            CameraQuery cameras = new CameraQuery { MaxResults = 1000, Ordering = EnumerationOrderEnum.CreatedAscending };
            EnumerationResult<Camera> page;
            do
            {
                page = await _Database.Cameras.EnumerateAsync(cameras, token).ConfigureAwait(false);
                foreach (Camera camera in page.Objects)
                {
                    DateTime cutoff = DateTime.UtcNow.AddDays(-camera.RetentionDays);
                    expired += await RemoveRecordingsAsync(camera.Id, cutoff, Int64.MaxValue, token).ConfigureAwait(false);
                    await RemoveEventsAsync(camera.Id, cutoff, token).ConfigureAwait(false);
                }

                cameras.ContinuationToken = page.ContinuationToken;
            }
            while (!page.EndOfResults);

            int overLimit = 0;
            long excess = await ExcessBytesAsync(token).ConfigureAwait(false);
            if (excess > 0) overLimit = await RemoveRecordingsAsync(null, null, excess, token).ConfigureAwait(false);

            WinkMetrics.RecordPruned("retention", expired);
            WinkMetrics.RecordPruned("storage", overLimit);
            if (expired + overLimit > 0) _Logging.Info("[Retention] removed " + expired + " expired recording(s) and " + overLimit + " to free space");
            return expired + overLimit;
        }

        #endregion

        #region Private-Methods

        private async Task<long> ExcessBytesAsync(CancellationToken token)
        {
            RecordingSettings limits = _Settings().Recording;
            long excess = 0;
            if (limits.MaxStorageGigabytes > 0)
                excess = await _Database.Recordings.TotalBytesAsync(token).ConfigureAwait(false) - (limits.MaxStorageGigabytes * _Gigabyte);

            long? free = _Storage.FreeBytes();
            if (limits.MinimumFreeGigabytes > 0 && free != null) excess = Math.Max(excess, (limits.MinimumFreeGigabytes * _Gigabyte) - free.Value);
            return excess;
        }

        private async Task<int> RemoveRecordingsAsync(string? cameraId, DateTime? startedBeforeUtc, long bytesToFree, CancellationToken token)
        {
            int removed = 0;
            long freed = 0;
            RecordingQuery query = new RecordingQuery
            {
                CameraId = cameraId, IsProtected = false, ToUtc = startedBeforeUtc, MaxResults = _BatchSize, Ordering = EnumerationOrderEnum.CreatedAscending
            };

            while (freed < bytesToFree)
            {
                EnumerationResult<Recording> batch = await _Database.Recordings.EnumerateAsync(query, token).ConfigureAwait(false);
                foreach (Recording recording in batch.Objects)
                {
                    if (freed >= bytesToFree) break;
                    if (!TryDeleteFile(recording.FilePath)) continue;
                    await _Database.Recordings.DeleteAsync(recording.Id, token).ConfigureAwait(false);
                    freed += recording.SizeBytes;
                    removed++;
                }

                if (batch.EndOfResults) break;
                query.ContinuationToken = batch.ContinuationToken;
            }

            return removed;
        }

        private async Task RemoveEventsAsync(string cameraId, DateTime startedBeforeUtc, CancellationToken token)
        {
            CameraEventQuery query = new CameraEventQuery { CameraId = cameraId, ToUtc = startedBeforeUtc, MaxResults = _BatchSize, Ordering = EnumerationOrderEnum.CreatedAscending };
            EnumerationResult<CameraEvent> batch;
            do
            {
                batch = await _Database.Events.EnumerateAsync(query, token).ConfigureAwait(false);
                foreach (CameraEvent cameraEvent in batch.Objects)
                {
                    if (TryDeleteFile(cameraEvent.SnapshotPath)) await _Database.Events.DeleteAsync(cameraEvent.Id, token).ConfigureAwait(false);
                }

                query.ContinuationToken = batch.ContinuationToken;
            }
            while (!batch.EndOfResults);
        }

        private bool TryDeleteFile(string? path)
        {
            try
            {
                _Storage.DeleteFile(path);
                return true;
            }
            catch (IOException ex)
            {
                _Logging.Warn("[Retention] could not delete " + path + ": " + ex.Message);
                return false;
            }
            catch (UnauthorizedAccessException ex)
            {
                _Logging.Warn("[Retention] could not delete " + path + ": " + ex.Message);
                return false;
            }
        }

        #endregion
    }
}

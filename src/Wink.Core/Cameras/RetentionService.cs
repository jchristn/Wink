namespace Wink.Core.Cameras
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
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
        private readonly OpenRecordings? _Open;
        private readonly LowRecordings? _Low;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="storage">Media directory.</param>
        /// <param name="settings">Current settings.</param>
        /// <param name="logging">Log.</param>
        /// <param name="open">Raw files kept for viewers, which are deleted with their recording.</param>
        /// <param name="low">Recordings of the cameras' smaller streams, which are kept only while a main recording covers them.</param>
        public RetentionService(DatabaseDriverBase database, MediaStorage storage, Func<WinkSettings> settings, LoggingModule logging, OpenRecordings? open = null, LowRecordings? low = null)
        {
            _Low = low;
            _Database = database ?? throw new ArgumentNullException(nameof(database));
            _Storage = storage ?? throw new ArgumentNullException(nameof(storage));
            _Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _Logging = logging ?? throw new ArgumentNullException(nameof(logging));
            _Open = open;
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Remove what is past its retention or over the storage limits, and video without motion that is older than its
        /// camera's StillRetentionHours.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Recordings removed.</returns>
        public async Task<int> RunAsync(CancellationToken token = default)
        {
            DateTime cutoff = DateTime.UtcNow.AddHours(-_Settings().Recording.RetentionHours);
            int expired = await RemoveRecordingsAsync(new RecordingQuery { ToUtc = cutoff }, cutoff, Int64.MaxValue, token).ConfigureAwait(false);
            await RemoveEventsAsync(cutoff, token).ConfigureAwait(false);
            int clips = await RemoveClipsAsync(token).ConfigureAwait(false);
            int still = await RemoveStillVideoAsync(token).ConfigureAwait(false);

            int overLimit = 0;
            long excess = await ExcessBytesAsync(token).ConfigureAwait(false);
            if (excess > 0) overLimit = await RemoveRecordingsAsync(new RecordingQuery(), null, excess, token).ConfigureAwait(false);
            int low = await SweepLowAsync(token).ConfigureAwait(false);
            WinkMetrics.RecordPruned("low_quality", low);

            WinkMetrics.RecordPruned("retention", expired);
            WinkMetrics.RecordPruned("storage", overLimit);
            WinkMetrics.RecordPruned("clip_retention", clips);
            WinkMetrics.RecordPruned("still", still);
            if (expired + overLimit + clips + still > 0)
                _Logging.Info("[Retention] removed " + expired + " expired recording(s), " + still + " without motion, " + overLimit + " to free space, and " + clips + " expired clip(s)");
            if (low > 0) _Logging.Debug("[Retention] removed " + low + " low quality file(s) without a main recording");
            return expired + overLimit + clips + still;
        }

        /// <summary>
        /// Delete recorded video that somebody chose. Saved clips are kept.
        /// </summary>
        /// <param name="query">Which video. Every segment that overlaps the range is deleted.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Number of segments deleted.</returns>
        public async Task<int> DeleteAsync(RecordingQuery query, CancellationToken token = default)
        {
            if (query == null) throw new ArgumentNullException(nameof(query));
            int removed = await RemoveRecordingsAsync(new RecordingQuery { CameraId = query.CameraId, FromUtc = query.FromUtc, ToUtc = query.ToUtc, HasMotion = query.HasMotion }, null, Int64.MaxValue, token).ConfigureAwait(false);

            // Deleted video must not stay watchable in low quality. With a motion filter, the sweep removes what no main
            // recording covers any more.
            if (_Low != null && query.HasMotion == null) _Low.DeleteRange(query.CameraId, query.FromUtc, query.ToUtc);
            return removed;
        }

        #endregion

        #region Private-Methods

        private async Task<long> ExcessBytesAsync(CancellationToken token)
        {
            RecordingSettings limits = _Settings().Recording;
            long excess = 0;
            if (limits.MaxStorageGigabytes > 0)
                excess = await _Database.Recordings.TotalBytesAsync(token).ConfigureAwait(false) + (_Low?.TotalBytes ?? 0) - (limits.MaxStorageGigabytes * _Gigabyte);

            long? free = _Storage.FreeBytes();
            if (limits.MinimumFreeGigabytes > 0 && free != null) excess = Math.Max(excess, (limits.MinimumFreeGigabytes * _Gigabyte) - free.Value);
            return excess;
        }

        private async Task<int> RemoveRecordingsAsync(RecordingQuery query, DateTime? endedBeforeUtc, long bytesToFree, CancellationToken token)
        {
            int removed = 0;
            long freed = 0;
            query.MaxResults = _BatchSize;
            query.Ordering = EnumerationOrderEnum.CreatedAscending;
            while (freed < bytesToFree)
            {
                EnumerationResult<Recording> batch = await _Database.Recordings.EnumerateAsync(query, token).ConfigureAwait(false);
                foreach (Recording recording in batch.Objects)
                {
                    if (freed >= bytesToFree) break;
                    if (endedBeforeUtc != null && recording.EndUtc > endedBeforeUtc) continue;
                    if (!TryDeleteFile(recording.FilePath)) continue;
                    await _Database.Recordings.DeleteAsync(recording.Id, token).ConfigureAwait(false);
                    _Open?.Forget(recording.Id);
                    freed += recording.SizeBytes;
                    removed++;
                }

                if (batch.EndOfResults) break;
                query.ContinuationToken = batch.ContinuationToken;
            }

            return removed;
        }

        private async Task<int> SweepLowAsync(CancellationToken token)
        {
            if (_Low == null) return 0;
            RecordingSettings recording = _Settings().Recording;

            // A file of the smaller stream can finish before the main recording of the same time is stored, and a recording
            // without motion is only discarded after the motion padding.
            TimeSpan grace = TimeSpan.FromSeconds(Math.Max(600, (2 * recording.SegmentSeconds) + recording.MotionPaddingSeconds + 60));
            try
            {
                return await _Low.SweepAsync(async (cameraId, fromUtc, toUtc, t) =>
                {
                    List<Recording> main = await _Database.Recordings.ReadRangeAsync(cameraId, fromUtc, toUtc, 100000, t).ConfigureAwait(false);
                    return main.Select(r => new TimeSpanRange { StartUtc = r.StartUtc, EndUtc = r.EndUtc }).ToList();
                }, grace, token).ConfigureAwait(false);
            }
            catch (IOException ex)
            {
                _Logging.Warn("[Retention] could not sweep low quality recordings: " + ex.Message);
                return 0;
            }
        }

        private async Task<int> RemoveStillVideoAsync(CancellationToken token)
        {
            WinkSettings settings = _Settings();
            int padding = settings.Recording.MotionPaddingSeconds;
            List<Camera> cameras = new List<Camera>();
            CameraQuery cameraQuery = new CameraQuery { MaxResults = _BatchSize };
            EnumerationResult<Camera> page;
            do
            {
                page = await _Database.Cameras.EnumerateAsync(cameraQuery, token).ConfigureAwait(false);
                cameras.AddRange(page.Objects.Where(c => c.StillRetentionHours != null && c.StillRetentionHours.Value < settings.Recording.RetentionHours));
                cameraQuery.ContinuationToken = page.ContinuationToken;
            }
            while (!page.EndOfResults);

            int removed = 0;
            foreach (Camera camera in cameras)
            {
                // Only segments recorded while motion detection ran: without it, nobody knows whether something happened.
                // Segments with motion, and segments next to motion, stay so that the video around an event plays.
                DateTime cutoff = DateTime.UtcNow.AddHours(-camera.StillRetentionHours!.Value);
                RecordingQuery query = new RecordingQuery
                {
                    CameraId = camera.Id, ToUtc = cutoff, HasMotion = false, MotionWatched = true, MaxResults = _BatchSize, Ordering = EnumerationOrderEnum.CreatedAscending
                };

                EnumerationResult<Recording> batch;
                do
                {
                    token.ThrowIfCancellationRequested();
                    batch = await _Database.Recordings.EnumerateAsync(query, token).ConfigureAwait(false);
                    foreach (Recording recording in batch.Objects)
                    {
                        if (recording.EndUtc > cutoff) continue;
                        if (await _Database.Events.HasMotionAsync(camera.Id, recording.StartUtc.AddSeconds(-padding), recording.EndUtc.AddSeconds(padding), token).ConfigureAwait(false)) continue;
                        if (!TryDeleteFile(recording.FilePath)) continue;
                        await _Database.Recordings.DeleteAsync(recording.Id, token).ConfigureAwait(false);
                        removed++;
                    }

                    query.ContinuationToken = batch.ContinuationToken;
                }
                while (!batch.EndOfResults);
            }

            return removed;
        }

        private async Task<int> RemoveClipsAsync(CancellationToken token)
        {
            int days = _Settings().Clips.RetentionDays;
            if (days < 1) return 0;

            int removed = 0;
            ClipQuery query = new ClipQuery { CreatedBeforeUtc = DateTime.UtcNow.AddDays(-days), MaxResults = _BatchSize, Ordering = EnumerationOrderEnum.CreatedAscending };
            EnumerationResult<Clip> batch;
            do
            {
                batch = await _Database.Clips.EnumerateAsync(query, token).ConfigureAwait(false);
                foreach (Clip clip in batch.Objects)
                {
                    if (!TryDeleteFile(clip.FilePath)) continue;
                    await _Database.Clips.DeleteAsync(clip.Id, token).ConfigureAwait(false);
                    removed++;
                }

                query.ContinuationToken = batch.ContinuationToken;
            }
            while (!batch.EndOfResults);
            return removed;
        }

        private async Task RemoveEventsAsync(DateTime startedBeforeUtc, CancellationToken token)
        {
            CameraEventQuery query = new CameraEventQuery { ToUtc = startedBeforeUtc, MaxResults = _BatchSize, Ordering = EnumerationOrderEnum.CreatedAscending };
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

namespace Wink.Core.Cameras
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Security.Cryptography;
    using System.Threading;
    using System.Threading.Channels;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Wink.Core.Database;
    using Wink.Core.Enums;
    using Wink.Core.Exceptions;
    using Wink.Core.Models;
    using Wink.Core.Requests;
    using Wink.Core.Responses;
    using Wink.Core.Settings;

    /// <summary>
    /// Saves pieces of the recordings as clips. Clips are made one at a time in the background, without converting the
    /// video, so they keep the quality of the camera.
    /// </summary>
    public class ClipService : IDisposable
    {
        #region Private-Members

        private const int _MaxSegments = 10000;
        private const string _Header = "[Clips] ";

        private readonly DatabaseDriverBase _Database;
        private readonly MediaStorage _Storage;
        private readonly StreamInspector _Inspector;
        private readonly Func<WinkSettings> _Settings;
        private readonly LoggingModule _Logging;
        private readonly Channel<string> _Queue = Channel.CreateUnbounded<string>(new UnboundedChannelOptions { SingleReader = true });
        private readonly CancellationTokenSource _Stopping = new CancellationTokenSource();
        private Task? _Loop = null;
        private bool _Disposed = false;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="storage">File storage.</param>
        /// <param name="inspector">Runs ffmpeg.</param>
        /// <param name="settings">Reads the current settings.</param>
        /// <param name="logging">Log.</param>
        public ClipService(DatabaseDriverBase database, MediaStorage storage, StreamInspector inspector, Func<WinkSettings> settings, LoggingModule logging)
        {
            _Database = database ?? throw new ArgumentNullException(nameof(database));
            _Storage = storage ?? throw new ArgumentNullException(nameof(storage));
            _Inspector = inspector ?? throw new ArgumentNullException(nameof(inspector));
            _Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _Logging = logging ?? throw new ArgumentNullException(nameof(logging));
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Start making clips, beginning with any that were unfinished when the server stopped.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task StartAsync(CancellationToken token = default)
        {
            EnumerationResult<Clip> unfinished = await _Database.Clips.EnumerateAsync(new ClipQuery { Status = ClipStatusEnum.Processing, MaxResults = 1000, Ordering = EnumerationOrderEnum.CreatedAscending }, token).ConfigureAwait(false);
            foreach (Clip clip in unfinished.Objects) _Queue.Writer.TryWrite(clip.Id);
            _Loop ??= Task.Run(() => LoopAsync(_Stopping.Token));
        }

        /// <summary>
        /// Stop. A clip that is being made is started again the next time.
        /// </summary>
        /// <returns>Task.</returns>
        public async Task StopAsync()
        {
            _Stopping.Cancel();
            _Queue.Writer.TryComplete();
            if (_Loop != null) await _Loop.ConfigureAwait(false);
        }

        /// <summary>
        /// Save a clip.
        /// </summary>
        /// <param name="camera">Camera.</param>
        /// <param name="request">Range and name.</param>
        /// <param name="createdBy">Who asked.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The clip, which is still being made.</returns>
        /// <exception cref="ArgumentException">Thrown when the range is not valid or has no video.</exception>
        public async Task<Clip> CreateAsync(Camera camera, ClipCreateRequest request, string? createdBy, CancellationToken token = default)
        {
            if (camera == null) throw new ArgumentNullException(nameof(camera));
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (request.EndUtc <= request.StartUtc) throw new ArgumentException("EndUtc must be later than StartUtc.");
            int limit = _Settings().Clips.MaxMinutes;
            if (request.EndUtc - request.StartUtc > TimeSpan.FromMinutes(limit)) throw new ArgumentException("A clip can be at most " + limit + " minutes long. Clips.MaxMinutes in settings changes this.");

            List<Recording> sources = await _Database.Recordings.ReadRangeAsync(camera.Id, request.StartUtc, request.EndUtc, 1, token).ConfigureAwait(false);
            if (sources.Count < 1) throw new ArgumentException("There is no recorded video in that range. The newest minute becomes available when its segment is complete.");

            Clip clip = new Clip
            {
                CameraId = camera.Id,
                CameraName = camera.Name,
                Name = String.IsNullOrWhiteSpace(request.Name) ? camera.Name : request.Name.Trim(),
                StartUtc = request.StartUtc,
                EndUtc = request.EndUtc,
                DurationMs = (long)(request.EndUtc - request.StartUtc).TotalMilliseconds,
                CreatedBy = createdBy
            };
            if (clip.Name.Length > 128) throw new ArgumentException("A name can have at most 128 characters.");
            await _Database.Clips.CreateAsync(clip, token).ConfigureAwait(false);
            _Queue.Writer.TryWrite(clip.Id);
            return clip;
        }

        /// <summary>
        /// Delete a clip and its file.
        /// </summary>
        /// <param name="clip">Clip.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task DeleteAsync(Clip clip, CancellationToken token = default)
        {
            if (clip == null) throw new ArgumentNullException(nameof(clip));
            _Storage.DeleteFile(clip.FilePath);
            await _Database.Clips.DeleteAsync(clip.Id, token).ConfigureAwait(false);
        }

        /// <summary>
        /// Share a clip with a public link. A clip that is already shared keeps its link.
        /// </summary>
        /// <param name="clip">Clip.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The clip with its link.</returns>
        public async Task<Clip> ShareAsync(Clip clip, CancellationToken token = default)
        {
            if (clip == null) throw new ArgumentNullException(nameof(clip));
            if (clip.Status == ClipStatusEnum.Failed) throw new ArgumentException("A clip that could not be saved cannot be shared.");
            if (!String.IsNullOrEmpty(clip.ShareToken)) return clip;

            // 24 random bytes: the link cannot be guessed, and it stays short enough to send in a message.
            string shareToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(24)).Replace('+', '-').Replace('/', '_').TrimEnd('=');
            await _Database.Clips.ShareAsync(clip.Id, shareToken, token).ConfigureAwait(false);
            return await _Database.Clips.ReadAsync(clip.Id, token).ConfigureAwait(false) ?? clip;
        }

        /// <summary>
        /// Stop sharing a clip. Its link stops working at once.
        /// </summary>
        /// <param name="clip">Clip.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The clip without a link.</returns>
        public async Task<Clip> UnshareAsync(Clip clip, CancellationToken token = default)
        {
            if (clip == null) throw new ArgumentNullException(nameof(clip));
            if (String.IsNullOrEmpty(clip.ShareToken)) return clip;
            await _Database.Clips.ShareAsync(clip.Id, null, token).ConfigureAwait(false);
            return await _Database.Clips.ReadAsync(clip.Id, token).ConfigureAwait(false) ?? clip;
        }

        /// <summary>
        /// When a clip is removed under the current settings.
        /// </summary>
        /// <param name="clip">Clip.</param>
        /// <returns>Time, or null when clips are kept for good.</returns>
        public DateTime? ExpiresUtc(Clip clip)
        {
            if (clip == null) throw new ArgumentNullException(nameof(clip));
            int days = _Settings().Clips.RetentionDays;
            return days < 1 ? null : clip.CreatedUtc.AddDays(days);
        }

        /// <summary>
        /// Release resources.
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        #endregion

        #region Protected-Methods

        /// <summary>
        /// Release resources.
        /// </summary>
        /// <param name="disposing">True when called from Dispose.</param>
        protected virtual void Dispose(bool disposing)
        {
            if (_Disposed) return;
            if (disposing)
            {
                _Stopping.Cancel();
                _Stopping.Dispose();
            }

            _Disposed = true;
        }

        #endregion

        #region Private-Methods

        private async Task LoopAsync(CancellationToken token)
        {
            try
            {
                await foreach (string id in _Queue.Reader.ReadAllAsync(token).ConfigureAwait(false))
                {
                    await MakeAsync(id, token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
                // Stopping.
            }
        }

        private async Task MakeAsync(string id, CancellationToken token)
        {
            try
            {
                Clip? clip = await _Database.Clips.ReadAsync(id, token).ConfigureAwait(false);
                if (clip == null || clip.Status != ClipStatusEnum.Processing) return;

                string path = "clips/" + clip.Id + ".mp4";
                try
                {
                    await CutAsync(clip, _Storage.Resolve(path), token).ConfigureAwait(false);
                    clip.FilePath = path;
                    clip.Status = ClipStatusEnum.Ready;
                }
                catch (Exception ex) when (ex is MediaProcessingException || ex is IOException || ex is UnauthorizedAccessException)
                {
                    _Logging.Warn(_Header + "could not save " + clip.Id + ": " + ex.Message);
                    _Storage.DeleteFile(path);
                    clip.Status = ClipStatusEnum.Failed;
                    clip.StatusMessage = ex.Message.Length > 500 ? ex.Message.Substring(0, 500) : ex.Message;
                }

                // The clip may have been renamed or deleted while it was being made.
                Clip? latest = await _Database.Clips.ReadAsync(id, token).ConfigureAwait(false);
                if (latest == null)
                {
                    _Storage.DeleteFile(path);
                    return;
                }

                clip.Name = latest.Name;
                clip.ShareToken = latest.ShareToken;
                clip.SharedUtc = latest.SharedUtc;
                await _Database.Clips.UpdateAsync(clip, token).ConfigureAwait(false);
                if (clip.Status == ClipStatusEnum.Ready) _Logging.Info(_Header + "saved " + clip.Name + " (" + clip.Id + ")");
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _Logging.Error(_Header + "could not save " + id + ": " + ex.Message);
            }
        }

        private async Task CutAsync(Clip clip, string target, CancellationToken token)
        {
            List<string> list = new List<string> { "ffconcat version 1.0" };
            DateTime? start = null;
            DateTime end = clip.StartUtc;
            TimeSpan missing = TimeSpan.Zero;
            foreach (Recording recording in await _Database.Recordings.ReadRangeAsync(clip.CameraId, clip.StartUtc, clip.EndUtc, _MaxSegments, token).ConfigureAwait(false))
            {
                string file = recording.FilePath == null ? String.Empty : _Storage.Resolve(recording.FilePath);
                RecordingIndex? index = file.Length < 1 ? null : await RecordingIndex.ReadAsync(file, token).ConfigureAwait(false);
                if (index == null) continue;

                list.Add("file '" + file.Replace("'", "'\\''", StringComparison.Ordinal) + "'");
                if (start == null)
                {
                    // Video can only start at a key frame, so the clip starts at the last one before the chosen time.
                    double inpoint = index.KeyFrameBefore((clip.StartUtc - recording.StartUtc).TotalSeconds);
                    start = recording.StartUtc.AddSeconds(inpoint);
                    if (inpoint > 0) list.Add("inpoint " + inpoint.ToString("0.000000", CultureInfo.InvariantCulture));
                }
                else if (recording.StartUtc - end > TimeSpan.FromSeconds(4)) missing += recording.StartUtc - end;

                end = recording.StartUtc.AddSeconds(index.DurationSeconds);
                if (end > clip.EndUtc)
                {
                    list.Add("outpoint " + (clip.EndUtc - recording.StartUtc).TotalSeconds.ToString("0.000000", CultureInfo.InvariantCulture));
                    end = clip.EndUtc;
                }
            }

            if (start == null) throw new MediaProcessingException("The recordings for this clip no longer exist.");
            clip.DurationMs = await _Inspector.JoinAsync(list, target, token).ConfigureAwait(false);
            if (clip.DurationMs < 1) throw new MediaProcessingException("The clip has no video.");

            if (clip.EndUtc - end > TimeSpan.FromSeconds(4)) missing += clip.EndUtc - end;
            if (start.Value - clip.StartUtc > TimeSpan.FromSeconds(4)) missing += start.Value - clip.StartUtc;
            clip.StatusMessage = missing > TimeSpan.Zero ? "Nothing was recorded for " + Math.Ceiling(missing.TotalSeconds).ToString("0", CultureInfo.InvariantCulture) + " seconds of this range." : null;
            clip.StartUtc = start.Value;
            clip.EndUtc = end;
            clip.SizeBytes = new FileInfo(target).Length;
        }

        #endregion
    }
}

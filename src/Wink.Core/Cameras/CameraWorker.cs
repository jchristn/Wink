namespace Wink.Core.Cameras
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Enums;
    using Wink.Core.Exceptions;
    using Wink.Core.Models;
    using Wink.Core.Observability;
    using Wink.Core.Responses;

    /// <summary>
    /// Runs one camera: records it, watches it for motion, and tracks whether it is online. Each stream process is
    /// restarted with increasing delays when it stops or stalls.
    /// </summary>
    public class CameraWorker : IDisposable
    {
        #region Public-Members

        /// <summary>
        /// Camera as it was when the worker started.
        /// </summary>
        public Camera Camera { get; }

        /// <summary>
        /// Current connection status.
        /// </summary>
        public CameraStatusEnum Status { get; private set; }

        #endregion

        #region Private-Members

        // Segments are named after the start of the ffmpeg run and numbered, never after the clock time they start at: after a
        // stall a camera sends its buffered video at once, ffmpeg cuts several segments within one second, and same-second
        // names overwrote each other. Names from older versions are still read when they are recovered.
        private const string _RunNameFormat = "yyyyMMdd'T'HHmmssfff'Z'";
        private const string _OldSegmentNameFormat = "yyyyMMdd'T'HHmmss'Z'";

        private static readonly TimeSpan _StallTimeout = TimeSpan.FromSeconds(20);
        private static readonly TimeSpan _MaxClockSkew = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan _HealthInterval = TimeSpan.FromSeconds(60);
        private static readonly TimeSpan _MaxBackoff = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan _MaxEventLength = TimeSpan.FromMinutes(5);
        private static readonly TimeSpan _SeenInterval = TimeSpan.FromMinutes(1);

        private readonly ICameraHost _Host;
        private readonly string _Header;
        private readonly CancellationTokenSource _Stopping = new CancellationTokenSource();
        private readonly SemaphoreSlim _StatusLock = new SemaphoreSlim(1, 1);
        private readonly List<Task> _Loops = new List<Task>();
        private long _MotionUpSinceTicks = 0;
        private DateTime _SeenStoredUtc = DateTime.MinValue;
        private bool _Disposed = false;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="camera">Camera.</param>
        /// <param name="host">Shared services.</param>
        public CameraWorker(Camera camera, ICameraHost host)
        {
            Camera = camera ?? throw new ArgumentNullException(nameof(camera));
            _Host = host ?? throw new ArgumentNullException(nameof(host));
            Status = camera.Status;
            _Header = "[Camera " + camera.Name + "] ";
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Start recording, motion detection, or status checks, depending on the camera.
        /// </summary>
        public void Start()
        {
            if (_Loops.Count > 0) return;
            if (String.IsNullOrWhiteSpace(Camera.MainStreamUrl) && String.IsNullOrWhiteSpace(Camera.SubStreamUrl))
            {
                // Discovery keeps the status of a camera that it can see but not open.
                if (Status != CameraStatusEnum.NeedsSignIn && Status != CameraStatusEnum.Offline)
                    _Loops.Add(Task.Run(() => SetStatusAsync(CameraStatusEnum.NeedsSignIn, "Sign in to this camera, or enter its stream address.", false)));
                return;
            }

            bool record = _Host.Settings.Recording.Enable && Camera.RecordingMode != RecordingModeEnum.Off;
            bool motion = _Host.Settings.Motion.Enable && (Camera.MotionEnabled || Camera.RecordingMode == RecordingModeEnum.Motion);

            // One loop decides the status, so that two streams of the same camera cannot report opposite states.
            if (record) _Loops.Add(Task.Run(() => SuperviseAsync("record", true, RecordOnceAsync)));

            // The smaller stream is recorded too, for watching on a slow connection. It never decides the status.
            if (record && _Host.Settings.Recording.LowQuality && HasSecondStream(Camera)) _Loops.Add(Task.Run(() => SuperviseAsync("record_low", false, RecordLowOnceAsync)));
            if (motion) _Loops.Add(Task.Run(() => SuperviseAsync("motion", !record, DetectMotionOnceAsync)));
            if (!record && !motion) _Loops.Add(Task.Run(HealthLoopAsync));
        }

        /// <summary>
        /// Stop, finishing the segment in progress.
        /// </summary>
        /// <returns>Task.</returns>
        public async Task StopAsync()
        {
            _Stopping.Cancel();
            try
            {
                await Task.WhenAll(_Loops).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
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
                _StatusLock.Dispose();
            }

            _Disposed = true;
        }

        #endregion

        #region Private-Methods

        private async Task SuperviseAsync(string purpose, bool ownsStatus, Func<Action, CancellationToken, Task<string>> runOnce)
        {
            CancellationToken token = _Stopping.Token;
            int failures = 0;
            while (!token.IsCancellationRequested)
            {
                bool cameUp = false;
                string reason;
                try
                {
                    reason = await runOnce(() =>
                    {
                        cameUp = true;
                        if (ownsStatus) _ = ReportOnlineAsync();
                    }, token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception ex)
                {
                    reason = StreamUrl.Redact(ex.Message);
                }

                if (token.IsCancellationRequested) return;

                // A stream that worked gets one quiet retry, because cameras drop connections now and then.
                failures = cameUp ? 1 : failures + 1;
                if (ownsStatus && !cameUp) await SetStatusAsync(CameraStatusEnum.Offline, reason, true).ConfigureAwait(false);
                WinkMetrics.RecordStreamRestart(purpose);
                _Host.Logging.Warn(_Header + purpose + " stream stopped: " + reason);

                TimeSpan delay = TimeSpan.FromSeconds(Math.Min(_MaxBackoff.TotalSeconds, Math.Pow(2, Math.Min(failures - 1, 6))));
                try
                {
                    await Task.Delay(delay, token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }

        private Task<string> RecordOnceAsync(Action onUp, CancellationToken token)
        {
            string directory = _Host.Storage.IncomingDirectory(Camera.Id);
            return RecordStreamAsync(CameraStreams.Main(Camera, _Host.Protector), directory, Camera.Id, StoreSegmentAsync, onUp, token);
        }

        private Task<string> RecordLowOnceAsync(Action onUp, CancellationToken token)
        {
            string directory = _Host.Low.IncomingDirectory(Camera.Id);
            return RecordStreamAsync(CameraStreams.Sub(Camera, _Host.Protector), directory, LowRecordings.OpenKey(Camera.Id), StoreLowSegmentAsync, onUp, token);
        }

        /// <summary>
        /// True when a camera has a second stream that differs from its main one.
        /// </summary>
        /// <param name="camera">Camera.</param>
        /// <returns>True when it has.</returns>
        internal static bool HasSecondStream(Camera camera)
        {
            return !String.IsNullOrWhiteSpace(camera.MainStreamUrl)
                && !String.IsNullOrWhiteSpace(camera.SubStreamUrl)
                && !String.Equals(camera.MainStreamUrl!.Trim(), camera.SubStreamUrl!.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        private async Task<string> RecordStreamAsync(string url, string directory, string openKey, Func<string, DateTime?, Task> store, Action onUp, CancellationToken token)
        {
            Directory.CreateDirectory(directory);
            await RecoverSegmentsAsync(directory, store).ConfigureAwait(false);

            List<string> args = StreamUrl.InputArguments(url);
            args.AddRange(new string[] { "-map", "0:v:0", "-c:v", "copy" });

            // Many cameras send G.711 audio, which MP4 cannot hold, so audio is always converted to AAC.
            if (Camera.AudioEnabled) args.AddRange(new string[] { "-map", "0:a:0?", "-c:a", "aac", "-b:a", "64k" });

            // flush_packets writes every part to the file as soon as it is complete, so it can be played at once.
            string run = DateTime.UtcNow.ToString(_RunNameFormat, CultureInfo.InvariantCulture);
            args.AddRange(new string[]
            {
                "-f", "segment", "-segment_time", _Host.Settings.Recording.SegmentSeconds.ToString(CultureInfo.InvariantCulture),
                "-segment_format", "mp4", "-segment_format_options", "movflags=+frag_keyframe+empty_moov+default_base_moof:flush_packets=1",
                "-reset_timestamps", "1", "-segment_list", "pipe:1", "-segment_list_type", "csv",
                Path.Combine(directory, run + "-%06d.mp4")
            });

            using (MediaProcess process = MediaProcess.Start(_Host.Settings.Media.FfmpegPath, args, onUp))
            using (CancellationTokenRegistration stop = token.Register(() => _ = process.StopAsync()))
            {
                Task watchdog = WatchAsync(process, token);
                DateTime? streamZeroUtc = null;
                int next = 0;
                _Host.Open.Add(openKey, SegmentPath(directory, run, next), null);
                string? line;
                while ((line = await process.OutputText.ReadLineAsync(CancellationToken.None).ConfigureAwait(false)) != null)
                {
                    // Each line is "name,start,end", in seconds of the stream, written when the segment is complete.
                    string[] parts = line.Split(',');
                    if (parts[0].Length == 0) continue;
                    DateTime? start = null;
                    DateTime? nextStart = null;
                    double from;
                    double to;
                    if (parts.Length >= 3
                        && Double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out from)
                        && Double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out to))
                    {
                        // The stream's own times keep segments that arrive together in their real order and spacing. The clock
                        // anchors them, and anchors them again when the two drift apart, as after a camera restarts its stream.
                        DateTime byClock = DateTime.UtcNow.AddSeconds(-Math.Max(0, to - from));
                        if (streamZeroUtc == null || (streamZeroUtc.Value.AddSeconds(from) - byClock).Duration() > _MaxClockSkew)
                            streamZeroUtc = byClock.AddSeconds(-from);
                        start = streamZeroUtc.Value.AddSeconds(from);
                        nextStart = streamZeroUtc.Value.AddSeconds(to);
                    }

                    // ffmpeg already writes the next segment, which can be played from now on.
                    next++;
                    _Host.Open.Add(openKey, SegmentPath(directory, run, next), nextStart);

                    await store(Path.Combine(directory, Path.GetFileName(parts[0])), start).ConfigureAwait(false);
                }

                await process.WaitAsync(CancellationToken.None).ConfigureAwait(false);
                await watchdog.ConfigureAwait(false);
                _Host.Open.RemoveMissing(openKey);
                return process.LastError;
            }
        }

        private static string SegmentPath(string directory, string run, int index)
        {
            return Path.Combine(directory, run + "-" + index.ToString("000000", CultureInfo.InvariantCulture) + ".mp4");
        }

        private async Task<string> DetectMotionOnceAsync(Action onUp, CancellationToken token)
        {
            int rate = _Host.Settings.Motion.FramesPerSecond;
            List<string> args = StreamUrl.InputArguments(CameraStreams.Sub(Camera, _Host.Protector));
            args.AddRange(new string[]
            {
                "-map", "0:v:0", "-vf", "fps=" + rate.ToString(CultureInfo.InvariantCulture) + ",scale=" + MotionDetector.FrameWidth + ":" + MotionDetector.FrameHeight + ":flags=area,format=gray",
                "-f", "rawvideo", "pipe:1"
            });

            MotionDetector detector = new MotionDetector(Camera.MotionSensitivity, Camera.MotionZones);
            int framesToStart = MotionDetector.FramesToStart(rate);
            CameraEvent? current = null;
            DateTime lastMotion = DateTime.MinValue;
            int streak = 0;
            DateTime streakStart = DateTime.MinValue;
            byte[] frame = new byte[MotionDetector.FrameBytes];

            using (MediaProcess process = MediaProcess.Start(_Host.Settings.Media.FfmpegPath, args, onUp))
            using (CancellationTokenRegistration stop = token.Register(process.Kill))
            {
                Task watchdog = WatchAsync(process, token);
                try
                {
                    while (await ReadFrameAsync(process.Output, frame).ConfigureAwait(false))
                    {
                        DateTime now = DateTime.UtcNow;
                        Interlocked.CompareExchange(ref _MotionUpSinceTicks, now.Ticks, 0);
                        double score = detector.Score(frame);
                        bool moving = score >= detector.Threshold;
                        streak = moving ? streak + 1 : 0;
                        if (streak == 1) streakStart = now;

                        if (current == null)
                        {
                            if (streak < framesToStart) continue;
                            current = new CameraEvent
                            {
                                CameraId = Camera.Id,
                                EventType = CameraEventTypeEnum.Motion,
                                // The event starts with the first frame of the streak, not when the streak was long enough.
                                StartUtc = streakStart,
                                Score = Math.Round(score, 4),
                                Message = "Motion on " + Camera.Name
                            };
                            lastMotion = now;
                            await _Host.Database.Events.CreateAsync(current, CancellationToken.None).ConfigureAwait(false);
                            // A segment that ended after the motion began was stored before the event existed.
                            await _Host.Database.Recordings.MarkMotionAsync(Camera.Id, streakStart, now, CancellationToken.None).ConfigureAwait(false);
                            WinkMetrics.RecordEvent(current.EventType.ToString());
                            _Host.Logging.Info(_Header + "motion started");
                            _Host.OnMotionStarted(Camera, current);
                            _Host.OnCameraEvent(Camera, current);
                            continue;
                        }

                        if (moving)
                        {
                            lastMotion = now;
                            current.Score = Math.Max(current.Score, Math.Round(score, 4));
                        }

                        bool quiet = now - lastMotion >= TimeSpan.FromSeconds(_Host.Settings.Motion.CooldownSeconds);
                        if (quiet || now - current.StartUtc >= _MaxEventLength)
                        {
                            await _Host.Database.Events.SetEndAsync(current.Id, lastMotion, current.Score, CancellationToken.None).ConfigureAwait(false);
                            current = null;
                            streak = 0;
                        }
                    }
                }
                finally
                {
                    Interlocked.Exchange(ref _MotionUpSinceTicks, 0);
                    if (current != null) await _Host.Database.Events.SetEndAsync(current.Id, lastMotion, current.Score, CancellationToken.None).ConfigureAwait(false);
                }

                await process.WaitAsync(CancellationToken.None).ConfigureAwait(false);
                await watchdog.ConfigureAwait(false);
                return process.LastError;
            }
        }

        private static async Task<bool> ReadFrameAsync(Stream stream, byte[] frame)
        {
            int read = await stream.ReadAtLeastAsync(frame, frame.Length, false, CancellationToken.None).ConfigureAwait(false);
            return read == frame.Length;
        }

        private static async Task WatchAsync(MediaProcess process, CancellationToken token)
        {
            DateTime started = DateTime.UtcNow;
            while (!process.HasExited)
            {
                try
                {
                    await Task.Delay(1000, token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return;
                }

                if (DateTime.UtcNow - (process.LastProgressUtc ?? started) > _StallTimeout) process.Kill();
            }
        }

        private async Task HealthLoopAsync()
        {
            CancellationToken token = _Stopping.Token;
            while (!token.IsCancellationRequested)
            {
                try
                {
                    StreamTestResult result = await _Host.Inspector.TestAsync(CameraStreams.Sub(Camera, _Host.Protector), token).ConfigureAwait(false);
                    if (result.Success) await ReportOnlineAsync().ConfigureAwait(false);
                    else await SetStatusAsync(CameraStatusEnum.Offline, result.Message, true).ConfigureAwait(false);
                    await Task.Delay(_HealthInterval, token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (Exception ex)
                {
                    _Host.Logging.Warn(_Header + "status check failed: " + StreamUrl.Redact(ex.Message));
                    await Task.Delay(_HealthInterval, CancellationToken.None).ConfigureAwait(false);
                }
            }
        }

        private static async Task RecoverSegmentsAsync(string directory, Func<string, DateTime?, Task> store)
        {
            foreach (string file in Directory.GetFiles(directory, "*.mp4").OrderBy(f => f, StringComparer.Ordinal))
            {
                await store(file, null).ConfigureAwait(false);
            }
        }

        private DateTime StartFromName(string file)
        {
            string name = Path.GetFileNameWithoutExtension(file);
            DateTimeStyles utc = DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal;
            DateTime start;
            int dash = name.IndexOf('-');
            int index;
            if (dash > 0
                && DateTime.TryParseExact(name.Substring(0, dash), _RunNameFormat, CultureInfo.InvariantCulture, utc, out start)
                && Int32.TryParse(name.Substring(dash + 1), NumberStyles.None, CultureInfo.InvariantCulture, out index))
                return start.AddSeconds((double)index * _Host.Settings.Recording.SegmentSeconds);
            if (DateTime.TryParseExact(name, _OldSegmentNameFormat, CultureInfo.InvariantCulture, utc, out start)) return start;
            return File.GetCreationTimeUtc(file);
        }

        private async Task StoreSegmentAsync(string file, DateTime? knownStart)
        {
            try
            {
                if (!File.Exists(file)) return;

                // A segment left over from a crash has no list entry, so its start comes from its name.
                DateTime start = knownStart ?? StartFromName(file);

                Recording recording = new Recording { CameraId = Camera.Id, StartUtc = start };
                recording.FilePath = MediaStorage.RecordingPath(Camera.Id, recording.Id, start);
                string target = _Host.Storage.Resolve(recording.FilePath);
                recording.DurationMs = await _Host.Inspector.FinishSegmentAsync(file, target, CancellationToken.None).ConfigureAwait(false);
                if (recording.DurationMs < 1)
                {
                    _Host.Logging.Warn(_Header + "discarded a segment without video that started at " + start.ToString("u", CultureInfo.InvariantCulture));
                    if (File.Exists(target)) File.Delete(target);
                    await _Host.Open.FinishAsync(file).ConfigureAwait(false);
                    return;
                }

                recording.EndUtc = start.AddMilliseconds(recording.DurationMs);
                recording.SizeBytes = new FileInfo(target).Length;
                recording.HasMotion = await _Host.Database.Events.HasMotionAsync(Camera.Id, recording.StartUtc, recording.EndUtc, CancellationToken.None).ConfigureAwait(false);
                recording.MotionWatched = MotionWasWatching(start);

                // From here on, a playlist that does not show the raw file yet takes the finished recording.
                OpenRecording? open = _Host.Open.FindFile(file);
                if (open != null) open.RecordingId = recording.Id;
                await _Host.Database.Recordings.CreateAsync(recording, CancellationToken.None).ConfigureAwait(false);
                await _Host.Open.FinishAsync(file).ConfigureAwait(false);
                WinkMetrics.RecordRecording(recording.SizeBytes);

                if (Camera.RecordingMode == RecordingModeEnum.Motion && !recording.HasMotion && recording.MotionWatched)
                    _ = DiscardWithoutMotionAsync(recording);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Data.Common.DbException || ex is MediaProcessingException)
            {
                // The raw file stays in place and is picked up the next time recording starts.
                _Host.Logging.Error(_Header + "could not store a segment: " + ex.Message);
            }
        }

        private async Task StoreLowSegmentAsync(string file, DateTime? knownStart)
        {
            try
            {
                if (!File.Exists(file)) return;
                DateTime start = knownStart ?? StartFromName(file);
                LowRecording? recording = await _Host.Low.StoreAsync(Camera.Id, file, start, _Host.Inspector, CancellationToken.None).ConfigureAwait(false);

                // From here on, a playlist that does not show the raw file yet takes the finished recording.
                OpenRecording? open = _Host.Open.FindFile(file);
                if (open != null && recording != null) open.RecordingId = recording.Id;
                await _Host.Open.FinishAsync(file).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is MediaProcessingException)
            {
                // The raw file stays in place and is picked up the next time recording starts.
                _Host.Logging.Error(_Header + "could not store a low quality segment: " + ex.Message);
            }
        }

        private bool MotionWasWatching(DateTime sinceUtc)
        {
            long up = Interlocked.Read(ref _MotionUpSinceTicks);
            return up != 0 && up <= sinceUtc.Ticks;
        }

        private async Task DiscardWithoutMotionAsync(Recording recording)
        {
            // Motion that starts soon after a segment ends still needs it as lead-in, so wait before deciding.
            // When motion detection was not running, or Wink stops during the wait, the segment is kept.
            int padding = _Host.Settings.Recording.MotionPaddingSeconds;
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(padding + 2), _Stopping.Token).ConfigureAwait(false);
                if (!MotionWasWatching(recording.StartUtc)) return;
                if (await _Host.Database.Events.HasMotionAsync(Camera.Id, recording.StartUtc.AddSeconds(-padding), recording.EndUtc.AddSeconds(padding), _Stopping.Token).ConfigureAwait(false)) return;

                Recording? latest = await _Host.Database.Recordings.ReadAsync(recording.Id, _Stopping.Token).ConfigureAwait(false);
                if (latest == null) return;
                _Host.Storage.DeleteFile(latest.FilePath);
                await _Host.Database.Recordings.DeleteAsync(latest.Id, CancellationToken.None).ConfigureAwait(false);
                WinkMetrics.RecordPruned("no_motion", 1);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                _Host.Logging.Warn(_Header + "could not discard a segment without motion: " + ex.Message);
            }
        }

        private async Task ReportOnlineAsync()
        {
            if (Status == CameraStatusEnum.Online && DateTime.UtcNow - _SeenStoredUtc < _SeenInterval) return;
            await SetStatusAsync(CameraStatusEnum.Online, null, true).ConfigureAwait(false);
        }

        private async Task SetStatusAsync(CameraStatusEnum status, string? message, bool raiseEvents)
        {
            try
            {
                await _StatusLock.WaitAsync(_Stopping.Token).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is OperationCanceledException || ex is ObjectDisposedException)
            {
                return;
            }

            try
            {
                DateTime now = DateTime.UtcNow;
                if (status == CameraStatusEnum.Online && Status == status && now - _SeenStoredUtc < _SeenInterval) return;

                CameraStatusEnum previous = Status;
                string? detail = message != null && message.Length > 500 ? message.Substring(0, 500) : message;
                Status = status;
                await _Host.Database.Cameras.SetStatusAsync(Camera.Id, status, detail, status == CameraStatusEnum.Online ? now : null, CancellationToken.None).ConfigureAwait(false);
                if (status == CameraStatusEnum.Online) _SeenStoredUtc = now;

                bool lost = status == CameraStatusEnum.Offline && previous == CameraStatusEnum.Online;
                bool back = status == CameraStatusEnum.Online && previous == CameraStatusEnum.Offline;
                if (!raiseEvents || (!lost && !back)) return;

                CameraEvent record = new CameraEvent
                {
                    CameraId = Camera.Id,
                    EventType = lost ? CameraEventTypeEnum.CameraOffline : CameraEventTypeEnum.CameraOnline,
                    StartUtc = now,
                    EndUtc = now,
                    Message = Camera.Name + (lost ? " went offline" : " is back online")
                };
                await _Host.Database.Events.CreateAsync(record, CancellationToken.None).ConfigureAwait(false);
                WinkMetrics.RecordEvent(record.EventType.ToString());
                _Host.Logging.Info(_Header + (lost ? "offline: " + detail : "online"));
                _Host.OnCameraEvent(Camera, record);
            }
            catch (Exception ex)
            {
                _Host.Logging.Warn(_Header + "could not store the camera status: " + ex.Message);
            }
            finally
            {
                _StatusLock.Release();
            }
        }

        #endregion
    }
}

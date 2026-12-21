namespace Wink.Core.Cameras
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Channels;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Wink.Core.Database;
    using Wink.Core.Enums;
    using Wink.Core.Exceptions;
    using Wink.Core.Models;
    using Wink.Core.Notifications;
    using Wink.Core.Observability;
    using Wink.Core.Requests;
    using Wink.Core.Responses;
    using Wink.Core.Security;
    using Wink.Core.Settings;

    /// <summary>
    /// Runs every active camera, its live streams, and its motion snapshots.
    /// </summary>
    public class CameraManager : ICameraHost, IDisposable
    {
        #region Public-Members

        /// <inheritdoc />
        public DatabaseDriverBase Database { get; }

        /// <inheritdoc />
        public MediaStorage Storage { get; }

        /// <inheritdoc />
        public OpenRecordings Open { get; }

        /// <summary>
        /// Recordings of the cameras' smaller streams.
        /// </summary>
        public LowRecordings Low { get; }

        /// <inheritdoc />
        public StreamInspector Inspector { get; }

        /// <inheritdoc />
        public SecretProtector Protector { get; }

        /// <inheritdoc />
        public WinkSettings Settings
        {
            get
            {
                return _Settings();
            }
        }

        /// <inheritdoc />
        public LoggingModule Logging { get; }

        /// <summary>
        /// Live streams.
        /// </summary>
        public LiveStreamManager Live { get; }

        /// <summary>
        /// Sends alerts for camera events, or null for none.
        /// </summary>
        public INotificationService? Notifications { get; set; } = null;

        #endregion

        #region Private-Members

        private const string _Header = "[CameraManager] ";

        private readonly Func<WinkSettings> _Settings;
        private readonly IImageDescriber _Describer;
        private readonly ConcurrentDictionary<string, CameraWorker> _Workers = new ConcurrentDictionary<string, CameraWorker>(StringComparer.Ordinal);
        private readonly SemaphoreSlim _Lock = new SemaphoreSlim(1, 1);
        private readonly CancellationTokenSource _Stopping = new CancellationTokenSource();
        private readonly Channel<CameraEvent> _Analysis = Channel.CreateBounded<CameraEvent>(new BoundedChannelOptions(100) { FullMode = BoundedChannelFullMode.DropOldest });
        private Task? _AnalysisLoop = null;
        private Task? _SweepLoop = null;
        private bool _Disposed = false;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="protector">Encrypts and decrypts camera passwords.</param>
        /// <param name="settings">Current settings.</param>
        /// <param name="logging">Log.</param>
        /// <param name="describer">Describes pictures, or null for PolyPrompt.</param>
        public CameraManager(DatabaseDriverBase database, SecretProtector protector, Func<WinkSettings> settings, LoggingModule logging, IImageDescriber? describer = null)
        {
            Database = database ?? throw new ArgumentNullException(nameof(database));
            Protector = protector ?? throw new ArgumentNullException(nameof(protector));
            Logging = logging ?? throw new ArgumentNullException(nameof(logging));
            _Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _Describer = describer ?? new PolyPromptImageDescriber(protector);
            Storage = new MediaStorage(settings().Media.StorageDirectory);
            Open = new OpenRecordings(Storage);
            Low = new LowRecordings(Storage);
            Inspector = new StreamInspector(settings);
            Live = new LiveStreamManager(this);
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Start every active camera.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task StartAsync(CancellationToken token = default)
        {
            await Database.Events.CloseOpenAsync(DateTime.UtcNow, token).ConfigureAwait(false);

            CameraQuery query = new CameraQuery { MaxResults = 1000, Ordering = EnumerationOrderEnum.CreatedAscending };
            EnumerationResult<Camera> page;
            do
            {
                page = await Database.Cameras.EnumerateAsync(query, token).ConfigureAwait(false);
                foreach (Camera camera in page.Objects)
                {
                    await ApplyAsync(camera, token).ConfigureAwait(false);
                }

                query.ContinuationToken = page.ContinuationToken;
            }
            while (!page.EndOfResults);

            WinkMetrics.CameraStatusProvider = CountByStatus;
            WinkMetrics.LiveStreamsProvider = () => Live.Count;
            _AnalysisLoop = Task.Run(() => AnalysisLoopAsync(_Stopping.Token));
            _SweepLoop = Task.Run(() => SweepLoopAsync(_Stopping.Token));
            Logging.Info(_Header + _Workers.Count + " camera(s) started");
        }

        /// <summary>
        /// Start or restart a camera with its current settings, or stop it when it is not active.
        /// </summary>
        /// <param name="camera">Camera.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task ApplyAsync(Camera camera, CancellationToken token = default)
        {
            if (camera == null) throw new ArgumentNullException(nameof(camera));

            await _Lock.WaitAsync(token).ConfigureAwait(false);
            try
            {
                await StopWorkerAsync(camera.Id).ConfigureAwait(false);
                if (_Stopping.IsCancellationRequested) return;
                if (!camera.Active)
                {
                    await Database.Cameras.SetStatusAsync(camera.Id, CameraStatusEnum.Disabled, null, null, token).ConfigureAwait(false);
                    return;
                }

                if (camera.Status == CameraStatusEnum.Disabled)
                {
                    camera.Status = CameraStatusEnum.Unknown;
                    await Database.Cameras.SetStatusAsync(camera.Id, CameraStatusEnum.Unknown, null, null, token).ConfigureAwait(false);
                }

                CameraWorker worker = new CameraWorker(camera, this);
                _Workers[camera.Id] = worker;
                worker.Start();
            }
            finally
            {
                _Lock.Release();
            }
        }

        /// <summary>
        /// Stop a camera.
        /// </summary>
        /// <param name="cameraId">Camera identifier.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task RemoveAsync(string cameraId, CancellationToken token = default)
        {
            await _Lock.WaitAsync(token).ConfigureAwait(false);
            try
            {
                await StopWorkerAsync(cameraId).ConfigureAwait(false);
            }
            finally
            {
                _Lock.Release();
            }
        }

        /// <summary>
        /// Restart every camera so that changed recording or motion settings take effect.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task RestartAllAsync(CancellationToken token = default)
        {
            foreach (string id in _Workers.Keys.ToList())
            {
                Camera? camera = await Database.Cameras.ReadAsync(id, token).ConfigureAwait(false);
                if (camera != null) await ApplyAsync(camera, token).ConfigureAwait(false);
            }
        }

        /// <summary>
        /// Stop everything, finishing segments in progress.
        /// </summary>
        /// <returns>Task.</returns>
        public async Task StopAsync()
        {
            _Stopping.Cancel();
            _Analysis.Writer.TryComplete();
            await _Lock.WaitAsync().ConfigureAwait(false);
            try
            {
                await Task.WhenAll(_Workers.Keys.ToList().Select(StopWorkerAsync)).ConfigureAwait(false);
            }
            finally
            {
                _Lock.Release();
            }

            await Live.StopAsync(null).ConfigureAwait(false);
            if (_AnalysisLoop != null) await _AnalysisLoop.ConfigureAwait(false);
            if (_SweepLoop != null) await _SweepLoop.ConfigureAwait(false);
        }

        /// <inheritdoc />
        public void OnMotionStarted(Camera camera, CameraEvent cameraEvent)
        {
            _ = Task.Run(() => SnapshotAsync(camera, cameraEvent, _Stopping.Token));
        }

        /// <inheritdoc />
        public void OnCameraEvent(Camera camera, CameraEvent cameraEvent)
        {
            INotificationService? notifications = Notifications;
            if (notifications == null) return;
            try
            {
                notifications.Enqueue(camera, cameraEvent);
            }
            catch (Exception ex)
            {
                Logging.Warn(_Header + "could not queue an alert: " + ex.Message);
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
                foreach (CameraWorker worker in _Workers.Values) worker.Dispose();
                _Stopping.Dispose();
                _Lock.Dispose();
            }

            _Disposed = true;
        }

        #endregion

        #region Private-Methods

        private async Task StopWorkerAsync(string cameraId)
        {
            await Live.StopAsync(cameraId).ConfigureAwait(false);
            CameraWorker? worker;
            if (!_Workers.TryRemove(cameraId, out worker)) return;
            await worker.StopAsync().ConfigureAwait(false);
            worker.Dispose();
        }

        private IReadOnlyDictionary<string, int> CountByStatus()
        {
            return _Workers.Values.GroupBy(w => w.Status).ToDictionary(g => g.Key.ToString(), g => g.Count());
        }

        private async Task SnapshotAsync(Camera camera, CameraEvent cameraEvent, CancellationToken token)
        {
            try
            {
                string path = MediaStorage.SnapshotPath(camera.Id, cameraEvent.Id);
                await Inspector.SnapshotAsync(CameraStreams.Main(camera, Protector), Storage.Resolve(path), token).ConfigureAwait(false);
                await Database.Events.SetSnapshotAsync(cameraEvent.Id, path, token).ConfigureAwait(false);
                cameraEvent.SnapshotPath = path;
                if (Settings.Analysis.Enable && camera.AnalysisEnabled) _Analysis.Writer.TryWrite(cameraEvent);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                Logging.Warn(_Header + "no snapshot for motion on " + camera.Name + ": " + StreamUrl.Redact(ex.Message));
            }
        }

        private async Task AnalysisLoopAsync(CancellationToken token)
        {
            try
            {
                await foreach (CameraEvent cameraEvent in _Analysis.Reader.ReadAllAsync(token).ConfigureAwait(false))
                {
                    await DescribeAsync(cameraEvent, token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
            }
        }

        private async Task DescribeAsync(CameraEvent cameraEvent, CancellationToken token)
        {
            Stopwatch sw = Stopwatch.StartNew();
            try
            {
                Camera? camera = await Database.Cameras.ReadAsync(cameraEvent.CameraId, token).ConfigureAwait(false);
                if (camera == null || cameraEvent.SnapshotPath == null) return;
                byte[] jpeg = await File.ReadAllBytesAsync(Storage.Resolve(cameraEvent.SnapshotPath), token).ConfigureAwait(false);
                string? connectionId = Settings.Analysis.ConnectionId;
                AiConnection? connection = connectionId == null ? null : await Database.AiConnections.ReadAsync(connectionId, token).ConfigureAwait(false);
                if (connection == null || !connection.Active) throw new WinkException("Choose an active AI connection in settings (Analysis.ConnectionId).");
                string context = "Camera: " + camera.Name + (String.IsNullOrWhiteSpace(camera.Location) ? String.Empty : ". Location: " + camera.Location) + ".";
                string summary = await _Describer.DescribeAsync(connection, Settings.Analysis, jpeg, context, token).ConfigureAwait(false);
                await Database.Events.SetSummaryAsync(cameraEvent.Id, summary, token).ConfigureAwait(false);
                WinkMetrics.RecordAnalysis("success", sw.Elapsed.TotalSeconds);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                WinkMetrics.RecordAnalysis("failure", sw.Elapsed.TotalSeconds);
                Logging.Warn(_Header + "no AI description for event " + cameraEvent.Id + ": " + ex.Message);
            }
        }

        private async Task SweepLoopAsync(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    await Task.Delay(5000, token).ConfigureAwait(false);
                    await Live.SweepAsync().ConfigureAwait(false);
                    Open.Sweep();
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (Exception ex)
                {
                    Logging.Warn(_Header + "cleanup of live and kept files failed: " + ex.Message);
                }
            }
        }

        #endregion
    }
}

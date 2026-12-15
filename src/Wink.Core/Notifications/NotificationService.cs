namespace Wink.Core.Notifications
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Globalization;
    using System.Linq;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Channels;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Wink.Core.Cameras;
    using Wink.Core.Database;
    using Wink.Core.Enums;
    using Wink.Core.Models;
    using Wink.Core.Observability;
    using Wink.Core.Requests;
    using Wink.Core.Responses;
    using Wink.Core.Security;
    using Wink.Core.Settings;

    /// <summary>
    /// Turns camera events into alerts. Events wait in a bounded queue (the oldest is dropped when it is full) and one
    /// reader decides, for each, which phones and channels get an alert: the cooldown per camera and event type, the
    /// chosen cameras, the motion and offline switches, pause, and quiet hours in the household time zone. Each alert is
    /// sent with a timeout per attempt and retried with backoff when the failure may pass, and every phone or channel gets
    /// one delivery row with the outcome.
    /// Thread safety: safe for concurrent use.
    /// </summary>
    public class NotificationService : INotificationService, IDisposable
    {
        #region Public-Members

        /// <summary>
        /// Purpose of encrypted push tokens.
        /// </summary>
        public const string PushTokenPurpose = "notification-push-token";

        /// <summary>
        /// Purpose of encrypted channel secrets.
        /// </summary>
        public const string ChannelSecretPurpose = "notification-channel-secret";

        /// <summary>
        /// Events dropped because the queue was full.
        /// </summary>
        public long Dropped
        {
            get
            {
                return Interlocked.Read(ref _Dropped);
            }
        }

        /// <summary>
        /// Waits between attempts: the first after the first failure, and so on. The last repeats. Default 2 and 8 seconds.
        /// </summary>
        public IReadOnlyList<TimeSpan> RetryDelays
        {
            get
            {
                return _RetryDelays;
            }
            set
            {
                if (value == null || value.Count < 1) throw new ArgumentException("At least one retry delay is required.", nameof(RetryDelays));
                _RetryDelays = value.ToList();
            }
        }

        #endregion

        #region Private-Members

        private const string _Header = "[Notifications] ";

        private readonly DatabaseDriverBase _Database;
        private readonly SecretProtector _Protector;
        private readonly Func<WinkSettings> _Settings;
        private readonly LoggingModule _Logging;
        private readonly INotificationLinks? _Links;
        private readonly HttpClient _Http;
        private readonly ConcurrentDictionary<NotificationSenderTypeEnum, INotificationSender> _Senders = new ConcurrentDictionary<NotificationSenderTypeEnum, INotificationSender>();
        private readonly ConcurrentDictionary<string, DateTime> _LastAlert = new ConcurrentDictionary<string, DateTime>(StringComparer.Ordinal);
        private readonly Channel<NotificationRequest> _Queue;
        private readonly CancellationTokenSource _Stopping = new CancellationTokenSource();
        private IReadOnlyList<TimeSpan> _RetryDelays = new List<TimeSpan> { TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(8) };
        private IReadOnlyDictionary<string, int> _DeviceCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        private Task? _Reader = null;
        private Task? _Counter = null;
        private long _Dropped = 0;
        private long _Pending = 0;
        private bool _Disposed = false;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate with the ntfy and webhook senders. The relay sender is added with <see cref="AddSender"/>.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="protector">Decrypts push tokens and channel secrets.</param>
        /// <param name="settings">Current settings.</param>
        /// <param name="logging">Log.</param>
        /// <param name="snapshots">Reads event pictures for ntfy, or null to never attach them.</param>
        /// <param name="links">Makes links for ntfy and webhook alerts, or null for none.</param>
        /// <param name="capacity">Events the queue holds before the oldest is dropped, 1 to 100000. Default 500.</param>
        /// <exception cref="ArgumentNullException">Thrown when a required argument is null.</exception>
        public NotificationService(DatabaseDriverBase database, SecretProtector protector, Func<WinkSettings> settings, LoggingModule logging,
            INotificationSnapshotSource? snapshots = null, INotificationLinks? links = null, int capacity = 500)
        {
            _Database = database ?? throw new ArgumentNullException(nameof(database));
            _Protector = protector ?? throw new ArgumentNullException(nameof(protector));
            _Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _Logging = logging ?? throw new ArgumentNullException(nameof(logging));
            _Links = links;

            // Alerts go to addresses that people type in, so redirects are not followed.
            SocketsHttpHandler handler = new SocketsHttpHandler { AllowAutoRedirect = false, PooledConnectionLifetime = TimeSpan.FromMinutes(5) };
            _Http = new HttpClient(handler, true) { Timeout = Timeout.InfiniteTimeSpan };
            _Http.DefaultRequestHeaders.UserAgent.ParseAdd(Constants.ProductName + "/1.0");

            BoundedChannelOptions options = new BoundedChannelOptions(Math.Clamp(capacity, 1, 100000))
            {
                FullMode = BoundedChannelFullMode.DropOldest,
                SingleReader = true
            };
            _Queue = Channel.CreateBounded<NotificationRequest>(options, OnDropped);

            AddSender(new NtfyNotificationSender(_Http, snapshots));
            AddSender(new WebhookNotificationSender(_Http));
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Add or replace a sender.
        /// </summary>
        /// <param name="sender">Sender.</param>
        /// <exception cref="ArgumentNullException">Thrown when sender is null.</exception>
        public void AddSender(INotificationSender sender)
        {
            if (sender == null) throw new ArgumentNullException(nameof(sender));
            _Senders[sender.Sender] = sender;
        }

        /// <summary>
        /// Start the reader.
        /// </summary>
        public void Start()
        {
            if (_Reader != null) return;
            _Reader = Task.Run(() => ReadLoopAsync(_Stopping.Token));
            _Counter = Task.Run(() => CountLoopAsync(_Stopping.Token));
            WinkMetrics.NotificationDevicesProvider = () => _DeviceCounts;
        }

        /// <summary>
        /// Stop taking events, send what is queued for up to ten seconds, then stop.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task StopAsync(CancellationToken token = default)
        {
            _Queue.Writer.TryComplete();
            if (_Reader != null)
            {
                try
                {
                    await _Reader.WaitAsync(TimeSpan.FromSeconds(10), token).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is TimeoutException || ex is OperationCanceledException)
                {
                    _Logging.Warn(_Header + "stopped before every alert was sent");
                }
            }

            _Stopping.Cancel();
            if (_Counter != null)
            {
                try
                {
                    await _Counter.ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                }
            }

            if (_Reader != null)
            {
                try
                {
                    await _Reader.ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                }
            }
        }

        /// <inheritdoc />
        public bool Enqueue(Camera camera, CameraEvent cameraEvent)
        {
            if (camera == null || cameraEvent == null) return false;
            NotificationEventTypeEnum? type = Map(cameraEvent.EventType);
            if (type == null || !_Settings().Notifications.Enable) return false;

            NotificationRequest request = new NotificationRequest
            {
                EventId = cameraEvent.Id,
                EventType = type.Value,
                CameraId = camera.Id,
                CameraName = camera.Name,
                StartUtc = cameraEvent.StartUtc,
                QueuedUtc = DateTime.UtcNow
            };

            Interlocked.Increment(ref _Pending);
            if (_Queue.Writer.TryWrite(request)) return true;
            Interlocked.Decrement(ref _Pending);
            return false;
        }

        /// <summary>
        /// Wait until every queued event has been handled. For tests.
        /// </summary>
        /// <param name="timeoutMs">Most milliseconds to wait.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>True when nothing is waiting.</returns>
        public async Task<bool> FlushAsync(int timeoutMs, CancellationToken token = default)
        {
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (DateTime.UtcNow < deadline)
            {
                if (Interlocked.Read(ref _Pending) == 0) return true;
                await Task.Delay(20, token).ConfigureAwait(false);
            }

            return Interlocked.Read(ref _Pending) == 0;
        }

        /// <summary>
        /// Forget the cooldowns, so that the next event of each kind alerts. For tests.
        /// </summary>
        public void ResetCooldowns()
        {
            _LastAlert.Clear();
        }

        /// <inheritdoc />
        public async Task<NotificationDelivery?> SendTestAsync(NotificationTargetTypeEnum targetType, string id, CancellationToken token = default)
        {
            if (String.IsNullOrWhiteSpace(id)) throw new ArgumentNullException(nameof(id));

            WinkSettings settings = _Settings();
            NotificationTarget? target;
            if (targetType == NotificationTargetTypeEnum.Device)
            {
                NotificationDevice? device = await _Database.NotificationDevices.ReadAsync(id, token).ConfigureAwait(false);
                target = device == null ? null : Target(device);
            }
            else
            {
                NotificationChannel? channel = await _Database.NotificationChannels.ReadAsync(id, token).ConfigureAwait(false);
                target = channel == null ? null : Target(channel);
            }

            if (target == null) return null;

            NotificationMessage message = new NotificationMessage
            {
                EventType = NotificationEventTypeEnum.Test,
                StartUtc = DateTime.UtcNow,
                IncludeCameraNames = settings.Notifications.IncludeCameraNames,
                DashboardUrl = _Links?.DashboardUrl(null, null, DateTime.UtcNow),
                SnapshotWaitSeconds = 0
            };

            using (Activity? activity = WinkTelemetry.Source.StartActivity("notification dispatch"))
            {
                activity?.SetTag("wink.notification.event_type", NotificationEventTypeEnum.Test.ToString());
                return await DeliverAsync(message, target, settings, token).ConfigureAwait(false);
            }
        }

        /// <summary>
        /// Count the active phones by platform for the devices gauge.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task RefreshDeviceCountsAsync(CancellationToken token = default)
        {
            Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (NotificationPlatformEnum platform in Enum.GetValues<NotificationPlatformEnum>())
            {
                long count = await _Database.NotificationDevices.CountAsync(new NotificationDeviceQuery { Platform = platform, Active = true }, token).ConfigureAwait(false);
                counts[platform.ToString()] = (int)count;
            }

            _DeviceCounts = counts;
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
                _Queue.Writer.TryComplete();
                _Stopping.Cancel();
                _Stopping.Dispose();
                _Http.Dispose();
            }

            _Disposed = true;
        }

        #endregion

        #region Private-Methods

        private static NotificationEventTypeEnum? Map(CameraEventTypeEnum type)
        {
            switch (type)
            {
                case CameraEventTypeEnum.Motion:
                    return NotificationEventTypeEnum.Motion;
                case CameraEventTypeEnum.CameraOffline:
                    return NotificationEventTypeEnum.CameraOffline;
                case CameraEventTypeEnum.CameraOnline:
                    return NotificationEventTypeEnum.CameraOnline;
                default:
                    return null;
            }
        }

        private void OnDropped(NotificationRequest request)
        {
            Interlocked.Increment(ref _Dropped);
            Interlocked.Decrement(ref _Pending);
            WinkMetrics.RecordNotificationDropped();
            _Logging.Warn(_Header + "queue full, dropped the alert for " + request.EventType + " on camera " + request.CameraId);
        }

        private async Task ReadLoopAsync(CancellationToken token)
        {
            try
            {
                await foreach (NotificationRequest request in _Queue.Reader.ReadAllAsync(token).ConfigureAwait(false))
                {
                    try
                    {
                        await ProcessAsync(request, token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) when (token.IsCancellationRequested)
                    {
                        return;
                    }
                    catch (Exception ex)
                    {
                        _Logging.Warn(_Header + "could not send the alert for " + request.EventType + " on camera " + request.CameraId + ": " + ex.Message);
                    }
                    finally
                    {
                        Interlocked.Decrement(ref _Pending);
                    }
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
            }
        }

        private async Task CountLoopAsync(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    await RefreshDeviceCountsAsync(token).ConfigureAwait(false);
                    await Task.Delay(TimeSpan.FromMinutes(1), token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception ex)
                {
                    _Logging.Debug(_Header + "could not count phones: " + ex.Message);
                    try
                    {
                        await Task.Delay(TimeSpan.FromMinutes(1), token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        return;
                    }
                }
            }
        }

        private async Task ProcessAsync(NotificationRequest request, CancellationToken token)
        {
            WinkMetrics.RecordNotificationStage("queued", (DateTime.UtcNow - request.QueuedUtc).TotalSeconds);
            WinkSettings settings = _Settings();
            NotificationSettings notifications = settings.Notifications;
            if (!notifications.Enable) return;

            using (Activity? root = WinkTelemetry.Source.StartActivity("notification dispatch"))
            {
                root?.SetTag("wink.notification.event_type", request.EventType.ToString());
                root?.SetTag("wink.event.id", request.EventId);
                root?.SetTag("wink.camera.id", request.CameraId);

                if (!PassesCooldown(request, notifications.CooldownSeconds))
                {
                    root?.SetTag("wink.notification.cooldown", true);
                    return;
                }

                List<NotificationTarget> targets;
                Stopwatch rules = Stopwatch.StartNew();
                using (Activity? stage = WinkTelemetry.Source.StartActivity("stage:rules"))
                {
                    targets = await CollectAsync(request, settings, token).ConfigureAwait(false);
                    stage?.SetTag("wink.notification.targets", targets.Count);
                }

                WinkMetrics.RecordNotificationStage("rules", rules.Elapsed.TotalSeconds);
                if (targets.Count < 1) return;

                NotificationMessage message = new NotificationMessage
                {
                    EventId = request.EventId,
                    EventType = request.EventType,
                    CameraId = request.CameraId,
                    CameraName = request.CameraName,
                    StartUtc = request.StartUtc,
                    IncludeCameraNames = notifications.IncludeCameraNames,
                    DashboardUrl = _Links?.DashboardUrl(request.CameraId, request.EventId, request.StartUtc),
                    SnapshotUrl = request.EventType == NotificationEventTypeEnum.Motion ? _Links?.SnapshotUrl(request.CameraId, request.EventId, notifications.WebhookLinkMinutes) : null,
                    SnapshotWaitSeconds = notifications.SnapshotWaitSeconds
                };

                Stopwatch send = Stopwatch.StartNew();
                await Task.WhenAll(targets.Select(t => DeliverAsync(message, t, settings, token))).ConfigureAwait(false);
                WinkMetrics.RecordNotificationStage("send", send.Elapsed.TotalSeconds);
            }
        }

        private bool PassesCooldown(NotificationRequest request, int cooldownSeconds)
        {
            if (cooldownSeconds < 1) return true;
            string key = request.CameraId + "|" + request.EventType;
            DateTime now = DateTime.UtcNow;
            DateTime last;
            if (_LastAlert.TryGetValue(key, out last) && now - last < TimeSpan.FromSeconds(cooldownSeconds)) return false;
            _LastAlert[key] = now;

            // Forget cameras that have been quiet for a long time, so the table does not grow.
            if (_LastAlert.Count > 1000)
            {
                foreach (KeyValuePair<string, DateTime> kvp in _LastAlert.Where(k => now - k.Value > TimeSpan.FromHours(1)).ToList())
                {
                    _LastAlert.TryRemove(kvp.Key, out _);
                }
            }

            return true;
        }

        private async Task<List<NotificationTarget>> CollectAsync(NotificationRequest request, WinkSettings settings, CancellationToken token)
        {
            List<NotificationTarget> targets = new List<NotificationTarget>();
            bool motion = request.EventType == NotificationEventTypeEnum.Motion;
            DateTime now = DateTime.UtcNow;
            TimeZoneInfo zone = QuietHours.Zone(settings.Cameras.TimeZone);

            NotificationDeviceQuery devices = new NotificationDeviceQuery { CameraId = request.CameraId, Active = true, MaxResults = 1000, Ordering = EnumerationOrderEnum.CreatedAscending };
            EnumerationResult<NotificationDevice> devicePage;
            do
            {
                devicePage = await _Database.NotificationDevices.EnumerateAsync(devices, token).ConfigureAwait(false);
                foreach (NotificationDevice device in devicePage.Objects)
                {
                    if (motion ? !device.MotionAlerts : !device.OfflineAlerts) continue;
                    NotificationTarget target = Target(device);
                    if (device.PausedUntilUtc != null && device.PausedUntilUtc.Value > now)
                    {
                        target.SkipReason = "Paused until " + device.PausedUntilUtc.Value.ToString("u", CultureInfo.InvariantCulture) + ".";
                        target.SkipReasonCode = NotificationReasonEnum.Paused;
                        target.SkipUntilUtc = device.PausedUntilUtc.Value;
                    }
                    else if (QuietHours.IsQuiet(device.QuietStartMinute, device.QuietEndMinute, now, zone))
                    {
                        target.SkipUntilUtc = QuietHours.EndUtc(device.QuietEndMinute!.Value, now, zone);
                        target.SkipReason = "Quiet hours until " + target.SkipUntilUtc.Value.ToString("u", CultureInfo.InvariantCulture) + ".";
                        target.SkipReasonCode = NotificationReasonEnum.QuietHours;
                    }
                    targets.Add(target);
                }

                devices.ContinuationToken = devicePage.ContinuationToken;
            }
            while (!devicePage.EndOfResults);

            NotificationChannelQuery channels = new NotificationChannelQuery { CameraId = request.CameraId, Active = true, MaxResults = 1000, Ordering = EnumerationOrderEnum.CreatedAscending };
            EnumerationResult<NotificationChannel> channelPage;
            do
            {
                channelPage = await _Database.NotificationChannels.EnumerateAsync(channels, token).ConfigureAwait(false);
                foreach (NotificationChannel channel in channelPage.Objects)
                {
                    if (motion ? !channel.MotionAlerts : !channel.OfflineAlerts) continue;
                    targets.Add(Target(channel));
                }

                channels.ContinuationToken = channelPage.ContinuationToken;
            }
            while (!channelPage.EndOfResults);

            return targets;
        }

        private NotificationTarget Target(NotificationDevice device)
        {
            return new NotificationTarget
            {
                TargetType = NotificationTargetTypeEnum.Device,
                Id = device.Id,
                Name = device.Name,
                Locale = AlertText.Resolve(device.Locale),
                Device = device,
                PushToken = _Protector.Unprotect(PushTokenPurpose, device.PushTokenEncrypted)
            };
        }

        private NotificationTarget Target(NotificationChannel channel)
        {
            return new NotificationTarget
            {
                TargetType = NotificationTargetTypeEnum.Channel,
                Id = channel.Id,
                Name = channel.Name,
                // ntfy and webhooks are written in the server's language. Wink has no household language yet, so English.
                Locale = AlertText.DefaultLocale,
                Channel = channel,
                Secret = _Protector.Unprotect(ChannelSecretPurpose, channel.SecretEncrypted)
            };
        }

        private static NotificationSenderTypeEnum SenderType(NotificationTarget target)
        {
            if (target.TargetType == NotificationTargetTypeEnum.Device || target.Channel == null) return NotificationSenderTypeEnum.Relay;
            return target.Channel.Type == NotificationChannelTypeEnum.Webhook ? NotificationSenderTypeEnum.Webhook : NotificationSenderTypeEnum.Ntfy;
        }

        private INotificationSender? ResolveSender(NotificationTarget target, WinkSettings settings, out string? reason, out NotificationReasonEnum? code)
        {
            reason = null;
            code = null;
            NotificationSenderTypeEnum type = SenderType(target);
            if (type == NotificationSenderTypeEnum.Relay)
            {
                // Phones get alerts through RelayNotificationSender, added with AddSender when the server starts. It returns
                // Gone for a token the relay no longer accepts, so that the phone is deactivated in DeliverAsync.
                if (!settings.Notifications.Relay.Enable)
                {
                    reason = "The relay is off. Turn it on in Settings to send alerts to the Wink app.";
                    code = NotificationReasonEnum.RelayOff;
                    return null;
                }

                INotificationSender? relay;
                if (!_Senders.TryGetValue(NotificationSenderTypeEnum.Relay, out relay) || relay == null)
                {
                    reason = "The relay is not available in this build.";
                    code = NotificationReasonEnum.SenderUnavailable;
                    return null;
                }

                return relay;
            }

            INotificationSender? sender;
            if (_Senders.TryGetValue(type, out sender) && sender != null) return sender;
            reason = "No sender for " + type + ".";
            code = NotificationReasonEnum.SenderUnavailable;
            return null;
        }

        private async Task<NotificationDelivery> DeliverAsync(NotificationMessage message, NotificationTarget target, WinkSettings settings, CancellationToken token)
        {
            NotificationSettings notifications = settings.Notifications;
            NotificationDelivery delivery = new NotificationDelivery
            {
                EventId = message.EventId,
                CameraId = message.CameraId,
                CameraName = message.CameraName,
                EventType = message.EventType,
                TargetType = target.TargetType,
                TargetId = target.Id,
                TargetName = target.Name,
                Sender = SenderType(target)
            };

            string? reason = target.SkipReason;
            NotificationReasonEnum? code = target.SkipReasonCode;
            INotificationSender? sender = reason == null ? ResolveSender(target, settings, out reason, out code) : null;
            if (sender == null)
            {
                delivery.Outcome = NotificationOutcomeEnum.Skipped;
                delivery.Error = reason;
                delivery.Reason = code ?? NotificationReasonEnum.Unexpected;
                delivery.ReasonUntilUtc = target.SkipUntilUtc;
            }
            else
            {
                await SendWithRetriesAsync(sender, message, target, notifications, delivery, token).ConfigureAwait(false);
            }

            try
            {
                await _Database.NotificationDeliveries.CreateAsync(delivery, token).ConfigureAwait(false);
                if (delivery.Outcome != NotificationOutcomeEnum.Skipped)
                {
                    bool delivered = delivery.Outcome == NotificationOutcomeEnum.Delivered;
                    if (target.TargetType == NotificationTargetTypeEnum.Device)
                    {
                        await _Database.NotificationDevices.SetResultAsync(target.Id, delivered, delivery.Error, delivery.Reason, delivery.CreatedUtc, token).ConfigureAwait(false);
                        if (delivery.Outcome == NotificationOutcomeEnum.Gone)
                        {
                            await _Database.NotificationDevices.SetInactiveAsync(target.Id, NotificationInactiveReasonEnum.TokenExpired, token).ConfigureAwait(false);
                            _Logging.Info(_Header + "phone " + target.Id + " no longer takes alerts and was turned off");
                        }
                    }
                    else
                    {
                        await _Database.NotificationChannels.SetResultAsync(target.Id, delivered, delivery.Error, delivery.Reason, delivery.CreatedUtc, token).ConfigureAwait(false);
                    }
                }
            }
            catch (Exception ex) when (!(ex is OperationCanceledException && token.IsCancellationRequested))
            {
                _Logging.Warn(_Header + "could not store the result of an alert to " + target.Id + ": " + ex.Message);
            }

            WinkMetrics.RecordNotification(delivery.Sender.ToString(), delivery.Outcome.ToString(), delivery.EventType.ToString(),
                delivery.Outcome == NotificationOutcomeEnum.Skipped ? null : delivery.DurationMs / 1000.0);
            if (delivery.Outcome != NotificationOutcomeEnum.Delivered && delivery.Outcome != NotificationOutcomeEnum.Skipped)
                _Logging.Warn(_Header + delivery.Sender + " alert to " + target.Id + " " + delivery.Outcome + ": " + delivery.Error);
            return delivery;
        }

        private async Task SendWithRetriesAsync(INotificationSender sender, NotificationMessage message, NotificationTarget target, NotificationSettings settings, NotificationDelivery delivery, CancellationToken token)
        {
            Stopwatch sw = Stopwatch.StartNew();
            NotificationSendResult result = NotificationSendResult.Failed(NotificationReasonEnum.NotSent, "Not sent.", null, false);
            int attempts = settings.MaxAttempts;
            for (int attempt = 1; attempt <= attempts; attempt++)
            {
                delivery.Attempts = attempt;
                using (Activity? activity = WinkTelemetry.Source.StartActivity(sender.Sender.ToString().ToLowerInvariant() + " send"))
                using (CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(token))
                {
                    activity?.SetTag("wink.notification.target_type", target.TargetType.ToString());
                    activity?.SetTag("wink.notification.target_id", target.Id);
                    activity?.SetTag("wink.notification.attempt", attempt);
                    timeout.CancelAfter(settings.SendTimeoutMs);
                    try
                    {
                        result = await sender.SendAsync(message, target, timeout.Token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) when (!token.IsCancellationRequested)
                    {
                        result = NotificationSendResult.Failed(NotificationReasonEnum.Timeout, "No answer within " + settings.SendTimeoutMs + " ms.", null, true);
                    }
                    catch (HttpRequestException ex)
                    {
                        result = NotificationSendResult.Failed(NotificationReasonEnum.Unreachable, ex.Message, ex.StatusCode == null ? null : (int)ex.StatusCode.Value, true);
                    }
                    catch (Exception ex) when (!(ex is OperationCanceledException))
                    {
                        result = NotificationSendResult.Failed(NotificationReasonEnum.Unexpected, ex.Message, null, false);
                    }

                    if (result.StatusCode != null) activity?.SetTag("http.response.status_code", result.StatusCode.Value);
                    activity?.SetTag("wink.notification.outcome", result.Outcome.ToString());
                    if (result.Outcome == NotificationOutcomeEnum.Delivered) activity?.SetStatus(ActivityStatusCode.Ok);
                    else activity?.SetStatus(ActivityStatusCode.Error, result.Error);
                }

                if (result.Outcome == NotificationOutcomeEnum.Delivered || result.Outcome == NotificationOutcomeEnum.Gone || !result.Temporary) break;
                if (attempt < attempts) await Task.Delay(Delay(attempt), token).ConfigureAwait(false);
            }

            delivery.Outcome = result.Outcome;
            delivery.StatusCode = result.StatusCode;
            delivery.Error = result.Outcome == NotificationOutcomeEnum.Delivered ? null : result.Error;
            delivery.Reason = result.Outcome == NotificationOutcomeEnum.Delivered ? null : result.Reason ?? DefaultReason(result);
            delivery.DurationMs = (long)sw.Elapsed.TotalMilliseconds;
        }

        private static NotificationReasonEnum DefaultReason(NotificationSendResult result)
        {
            switch (result.Outcome)
            {
                case NotificationOutcomeEnum.Gone:
                    return NotificationReasonEnum.TokenExpired;
                case NotificationOutcomeEnum.RateLimited:
                    return NotificationReasonEnum.RateLimited;
                case NotificationOutcomeEnum.Skipped:
                    return NotificationReasonEnum.NotSent;
                default:
                    return result.StatusCode != null ? NotificationReasonEnum.HttpStatus : NotificationReasonEnum.Unexpected;
            }
        }

        private TimeSpan Delay(int attempt)
        {
            IReadOnlyList<TimeSpan> delays = _RetryDelays;
            return delays[Math.Min(attempt - 1, delays.Count - 1)];
        }

        #endregion
    }
}

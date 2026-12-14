namespace Wink.Core.Observability
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics.Metrics;

    /// <summary>
    /// Wink instruments. Recording is cheap when nothing is listening.
    /// </summary>
    public static class WinkMetrics
    {
        #region Public-Members

        /// <summary>
        /// Supplies the number of cameras for each status.
        /// </summary>
        public static Func<IReadOnlyDictionary<string, int>>? CameraStatusProvider { get; set; } = null;

        /// <summary>
        /// Supplies the number of live streams running.
        /// </summary>
        public static Func<int>? LiveStreamsProvider { get; set; } = null;

        /// <summary>
        /// Supplies the number of active phones that get alerts, for each platform.
        /// </summary>
        public static Func<IReadOnlyDictionary<string, int>>? NotificationDevicesProvider { get; set; } = null;

        #endregion

        #region Private-Members

        private static readonly Meter _Meter = new Meter(TelemetryNames.SourceName);
        private static readonly Counter<long> _Recordings = _Meter.CreateCounter<long>(TelemetryNames.RecordingsTotal, "{segment}", "Recording segments stored.");
        private static readonly Counter<long> _RecordingBytes = _Meter.CreateCounter<long>(TelemetryNames.RecordingBytes, "By", "Bytes of recordings stored.");
        private static readonly Counter<long> _RecordingsPruned = _Meter.CreateCounter<long>(TelemetryNames.RecordingsPruned, "{segment}", "Recording segments removed.");
        private static readonly Counter<long> _Events = _Meter.CreateCounter<long>(TelemetryNames.EventsTotal, "{event}", "Camera events.");
        private static readonly Counter<long> _StreamRestarts = _Meter.CreateCounter<long>(TelemetryNames.StreamRestarts, "{restart}", "Camera stream processes restarted.");
        private static readonly Counter<long> _Ffmpeg = _Meter.CreateCounter<long>(TelemetryNames.FfmpegInvocations, "{invocation}", "ffmpeg and ffprobe invocations.");
        private static readonly Histogram<double> _FfmpegDuration = _Meter.CreateHistogram<double>(TelemetryNames.FfmpegDuration, "s", "ffmpeg and ffprobe duration.");
        private static readonly Counter<long> _Analysis = _Meter.CreateCounter<long>(TelemetryNames.AnalysisTotal, "{analysis}", "AI descriptions.");
        private static readonly Histogram<double> _AnalysisDuration = _Meter.CreateHistogram<double>(TelemetryNames.AnalysisDuration, "s", "AI description duration.");
        private static readonly Counter<long> _Auth = _Meter.CreateCounter<long>(TelemetryNames.AuthRequests, "{request}", "Authentication outcomes.");
        private static readonly Counter<long> _Authz = _Meter.CreateCounter<long>(TelemetryNames.AuthzRequests, "{request}", "Authorization outcomes.");
        private static readonly Counter<long> _Notifications = _Meter.CreateCounter<long>(TelemetryNames.NotificationsTotal, "{alert}", "Alerts by sender, outcome, and event type.");
        private static readonly Histogram<double> _NotificationDuration = _Meter.CreateHistogram<double>(TelemetryNames.NotificationsDuration, "s", "Time to send one alert, over every attempt.");
        private static readonly Counter<long> _NotificationsDropped = _Meter.CreateCounter<long>(TelemetryNames.NotificationsDropped, "{alert}", "Alerts dropped because the queue was full.");
        private static readonly Histogram<double> _NotificationStage = _Meter.CreateHistogram<double>(TelemetryNames.NotificationsStageDuration, "s", "Time in each stage of an alert.");

        #endregion

        #region Constructors-and-Factories

        static WinkMetrics()
        {
            _Meter.CreateObservableGauge<int>(TelemetryNames.CameraStatus, ObserveCameras, "{camera}", "Cameras by status.");
            _Meter.CreateObservableGauge<int>(TelemetryNames.LiveStreams, () => LiveStreamsProvider?.Invoke() ?? 0, "{stream}", "Live streams running.");
            _Meter.CreateObservableGauge<int>(TelemetryNames.NotificationsDevices, ObserveNotificationDevices, "{device}", "Active phones that get alerts, by platform.");
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Record a stored segment.
        /// </summary>
        /// <param name="bytes">File size.</param>
        public static void RecordRecording(long bytes)
        {
            _Recordings.Add(1);
            _RecordingBytes.Add(bytes);
        }

        /// <summary>
        /// Record removed segments.
        /// </summary>
        /// <param name="reason">Why they were removed.</param>
        /// <param name="count">Segments removed.</param>
        public static void RecordPruned(string reason, int count)
        {
            if (count > 0) _RecordingsPruned.Add(count, Tag("reason", reason));
        }

        /// <summary>
        /// Record a camera event.
        /// </summary>
        /// <param name="type">Event type.</param>
        public static void RecordEvent(string type)
        {
            _Events.Add(1, Tag("type", type));
        }

        /// <summary>
        /// Record a restarted stream process.
        /// </summary>
        /// <param name="purpose">What the process does.</param>
        public static void RecordStreamRestart(string purpose)
        {
            _StreamRestarts.Add(1, Tag("purpose", purpose));
        }

        /// <summary>
        /// Record an ffmpeg or ffprobe run.
        /// </summary>
        /// <param name="operation">Operation.</param>
        /// <param name="outcome">Outcome.</param>
        /// <param name="seconds">Duration.</param>
        public static void RecordFfmpeg(string operation, string outcome, double seconds)
        {
            _Ffmpeg.Add(1, Tag("operation", operation), Tag("outcome", outcome));
            _FfmpegDuration.Record(seconds, Tag("operation", operation));
        }

        /// <summary>
        /// Record an AI description.
        /// </summary>
        /// <param name="outcome">Outcome.</param>
        /// <param name="seconds">Duration.</param>
        public static void RecordAnalysis(string outcome, double seconds)
        {
            _Analysis.Add(1, Tag("outcome", outcome));
            _AnalysisDuration.Record(seconds);
        }

        /// <summary>
        /// Record an authentication outcome.
        /// </summary>
        /// <param name="scheme">Scheme.</param>
        /// <param name="outcome">Outcome.</param>
        public static void RecordAuth(string scheme, string outcome)
        {
            _Auth.Add(1, Tag("scheme", scheme), Tag("outcome", outcome));
        }

        /// <summary>
        /// Record one alert to one phone or channel.
        /// </summary>
        /// <param name="sender">Relay, Ntfy, or Webhook.</param>
        /// <param name="outcome">Outcome.</param>
        /// <param name="eventType">Event type.</param>
        /// <param name="seconds">Time spent sending, or null when it was not sent.</param>
        public static void RecordNotification(string sender, string outcome, string eventType, double? seconds)
        {
            _Notifications.Add(1, Tag("sender", sender), Tag("outcome", outcome), Tag("event_type", eventType));
            if (seconds != null) _NotificationDuration.Record(seconds.Value, Tag("sender", sender));
        }

        /// <summary>
        /// Record an alert dropped because the queue was full.
        /// </summary>
        public static void RecordNotificationDropped()
        {
            _NotificationsDropped.Add(1);
        }

        /// <summary>
        /// Record the time an alert spent in one stage.
        /// </summary>
        /// <param name="stage">queued, rules, or send.</param>
        /// <param name="seconds">Duration.</param>
        public static void RecordNotificationStage(string stage, double seconds)
        {
            _NotificationStage.Record(Math.Max(0, seconds), Tag("stage", stage));
        }

        #endregion

        #region Private-Methods

        private static KeyValuePair<string, object?> Tag(string name, string value)
        {
            return new KeyValuePair<string, object?>(name, value);
        }

        private static IEnumerable<Measurement<int>> ObserveNotificationDevices()
        {
            IReadOnlyDictionary<string, int>? counts = NotificationDevicesProvider?.Invoke();
            if (counts == null) yield break;
            foreach (KeyValuePair<string, int> kvp in counts)
            {
                yield return new Measurement<int>(kvp.Value, Tag("platform", kvp.Key));
            }
        }

        private static IEnumerable<Measurement<int>> ObserveCameras()
        {
            IReadOnlyDictionary<string, int>? counts = CameraStatusProvider?.Invoke();
            if (counts == null) yield break;
            foreach (KeyValuePair<string, int> kvp in counts)
            {
                yield return new Measurement<int>(kvp.Value, Tag("status", kvp.Key));
            }
        }

        #endregion
    }
}

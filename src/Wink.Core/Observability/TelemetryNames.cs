namespace Wink.Core.Observability
{
    /// <summary>
    /// Names of Wink telemetry sources and instruments.
    /// </summary>
    public static class TelemetryNames
    {
        /// <summary>
        /// Wink meter and activity source.
        /// </summary>
        public const string SourceName = "Wink";

        /// <summary>
        /// Watson meter and activity source.
        /// </summary>
        public const string WatsonSourceName = "Watson";

        /// <summary>
        /// Outbound HTTP meter.
        /// </summary>
        public const string HttpClientMeterName = "System.Net.Http";

        /// <summary>
        /// Cameras by status.
        /// </summary>
        public const string CameraStatus = "wink.cameras";

        /// <summary>
        /// Recording segments stored.
        /// </summary>
        public const string RecordingsTotal = "wink.recordings.total";

        /// <summary>
        /// Bytes of recordings stored.
        /// </summary>
        public const string RecordingBytes = "wink.recordings.bytes";

        /// <summary>
        /// Recording segments removed, by reason.
        /// </summary>
        public const string RecordingsPruned = "wink.recordings.pruned";

        /// <summary>
        /// Camera events by type.
        /// </summary>
        public const string EventsTotal = "wink.events.total";

        /// <summary>
        /// Camera stream processes restarted.
        /// </summary>
        public const string StreamRestarts = "wink.camera.stream.restarts";

        /// <summary>
        /// Live streams running.
        /// </summary>
        public const string LiveStreams = "wink.live.streams";

        /// <summary>
        /// ffmpeg and ffprobe invocations.
        /// </summary>
        public const string FfmpegInvocations = "wink.ffmpeg.invocations";

        /// <summary>
        /// ffmpeg and ffprobe duration.
        /// </summary>
        public const string FfmpegDuration = "wink.ffmpeg.duration";

        /// <summary>
        /// AI descriptions by outcome.
        /// </summary>
        public const string AnalysisTotal = "wink.analysis.total";

        /// <summary>
        /// AI description duration.
        /// </summary>
        public const string AnalysisDuration = "wink.analysis.duration";

        /// <summary>
        /// Authentication outcomes.
        /// </summary>
        public const string AuthRequests = "wink.auth.requests";

        /// <summary>
        /// Authorization outcomes.
        /// </summary>
        public const string AuthzRequests = "wink.authz.requests";
    }
}

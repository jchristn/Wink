namespace Wink.Core.Responses
{
    using System;

    /// <summary>
    /// Server details for signed-in users.
    /// </summary>
    public class ServerInfoResponse
    {
        /// <summary>
        /// Server version.
        /// </summary>
        public string Version { get; set; } = String.Empty;

        /// <summary>
        /// Start time.
        /// </summary>
        public DateTime StartedUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Seconds since start.
        /// </summary>
        public long UptimeSeconds { get; set; } = 0;

        /// <summary>
        /// .NET runtime.
        /// </summary>
        public string Runtime { get; set; } = String.Empty;

        /// <summary>
        /// Operating system.
        /// </summary>
        public string OperatingSystem { get; set; } = String.Empty;

        /// <summary>
        /// ffmpeg version, or null when it was not found.
        /// </summary>
        public string? FfmpegVersion { get; set; } = null;

        /// <summary>
        /// Database provider.
        /// </summary>
        public string DatabaseType { get; set; } = String.Empty;

        /// <summary>
        /// Database schema version.
        /// </summary>
        public int SchemaVersion { get; set; } = 0;

        /// <summary>
        /// True when recording is on.
        /// </summary>
        public bool RecordingEnabled { get; set; } = true;

        /// <summary>
        /// True when motion detection is on.
        /// </summary>
        public bool MotionEnabled { get; set; } = true;

        /// <summary>
        /// True when AI descriptions are on.
        /// </summary>
        public bool AnalysisEnabled { get; set; } = false;

        /// <summary>
        /// True when camera discovery is on.
        /// </summary>
        public bool DiscoveryEnabled { get; set; } = true;

        /// <summary>
        /// Hours that recordings are kept, from Recording.RetentionHours in the settings file.
        /// </summary>
        public int RecordingRetentionHours { get; set; } = 0;

        /// <summary>
        /// Days that clips are kept, from Clips.RetentionDays in the settings file. 0 keeps them for good.
        /// </summary>
        public int ClipRetentionDays { get; set; } = 0;

        /// <summary>
        /// Where video is stored, from Media.StorageDirectory in the settings file.
        /// </summary>
        public string StorageDirectory { get; set; } = String.Empty;

        /// <summary>
        /// Settings file of the server.
        /// </summary>
        public string SettingsFile { get; set; } = String.Empty;

        /// <summary>
        /// Live streams running.
        /// </summary>
        public int LiveStreams { get; set; } = 0;
    }
}

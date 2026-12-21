namespace Wink.Core.Cameras
{
    using SyslogLogging;
    using Wink.Core.Database;
    using Wink.Core.Models;
    using Wink.Core.Security;
    using Wink.Core.Settings;

    /// <summary>
    /// Services that camera workers share.
    /// </summary>
    public interface ICameraHost
    {
        /// <summary>
        /// Database.
        /// </summary>
        DatabaseDriverBase Database { get; }

        /// <summary>
        /// Media directory.
        /// </summary>
        MediaStorage Storage { get; }

        /// <summary>
        /// Recording files that are still being written.
        /// </summary>
        OpenRecordings Open { get; }

        /// <summary>
        /// Recordings of the cameras' smaller streams.
        /// </summary>
        LowRecordings Low { get; }

        /// <summary>
        /// Short media operations.
        /// </summary>
        StreamInspector Inspector { get; }

        /// <summary>
        /// Encrypts and decrypts camera passwords.
        /// </summary>
        SecretProtector Protector { get; }

        /// <summary>
        /// Current settings.
        /// </summary>
        WinkSettings Settings { get; }

        /// <summary>
        /// Log.
        /// </summary>
        LoggingModule Logging { get; }

        /// <summary>
        /// Take a snapshot for a new motion event and, when enabled, describe it. Returns at once.
        /// </summary>
        /// <param name="camera">Camera.</param>
        /// <param name="cameraEvent">Event.</param>
        void OnMotionStarted(Camera camera, CameraEvent cameraEvent);

        /// <summary>
        /// A camera event was stored: motion started, or the camera went offline or came back. Queues alerts and returns at once.
        /// </summary>
        /// <param name="camera">Camera.</param>
        /// <param name="cameraEvent">Event.</param>
        void OnCameraEvent(Camera camera, CameraEvent cameraEvent);
    }
}

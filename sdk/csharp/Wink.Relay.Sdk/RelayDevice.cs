namespace Wink.Relay.Sdk
{
    using System;

    /// <summary>
    /// A phone registered with the relay. The token is never returned.
    /// </summary>
    public class RelayDevice
    {
        /// <summary>
        /// Device identifier, used to send alerts.
        /// </summary>
        public string Id { get; set; } = String.Empty;

        /// <summary>
        /// Server identifier.
        /// </summary>
        public string ServerId { get; set; } = String.Empty;

        /// <summary>
        /// Platform.
        /// </summary>
        public PlatformEnum Platform { get; set; } = PlatformEnum.Ios;

        /// <summary>
        /// When the last push was accepted.
        /// </summary>
        public DateTime? LastPushUtc { get; set; } = null;

        /// <summary>
        /// When the last push failed.
        /// </summary>
        public DateTime? LastFailureUtc { get; set; } = null;

        /// <summary>
        /// Why the last push failed.
        /// </summary>
        public string? LastFailure { get; set; } = null;

        /// <summary>
        /// False when Expo said the token is gone.
        /// </summary>
        public bool Active { get; set; } = true;

        /// <summary>
        /// When the device registered.
        /// </summary>
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// When the device last changed.
        /// </summary>
        public DateTime LastUpdateUtc { get; set; } = DateTime.UtcNow;
    }
}

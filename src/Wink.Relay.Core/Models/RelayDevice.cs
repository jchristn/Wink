namespace Wink.Relay.Core.Models
{
    using System;
    using System.Text.Json.Serialization;
    using Wink.Relay.Core.Enums;
    using Wink.Relay.Core.Helpers;

    /// <summary>
    /// A phone that can receive alerts from one server. Its push token is kept encrypted and never returned.
    /// </summary>
    public class RelayDevice
    {
        #region Public-Members

        /// <summary>
        /// Identifier (prefix "rdv_").
        /// </summary>
        public string Id { get; set; } = IdGenerator.Generate(Constants.DeviceIdPrefix);

        /// <summary>
        /// Server the device belongs to.
        /// </summary>
        public string ServerId { get; set; } = String.Empty;

        /// <summary>
        /// Platform.
        /// </summary>
        public PlatformEnum Platform { get; set; } = PlatformEnum.Ios;

        /// <summary>
        /// Expo push token, encrypted with the relay's key. Never serialized.
        /// </summary>
        [JsonIgnore]
        public string TokenEncrypted { get; set; } = String.Empty;

        /// <summary>
        /// SHA-256 of the push token in hexadecimal, unique per server, so that registering again finds the device. Never serialized.
        /// </summary>
        [JsonIgnore]
        public string TokenHash { get; set; } = String.Empty;

        /// <summary>
        /// Last push that Expo accepted.
        /// </summary>
        public DateTime? LastPushUtc { get; set; } = null;

        /// <summary>
        /// Last failed push.
        /// </summary>
        public DateTime? LastFailureUtc { get; set; } = null;

        /// <summary>
        /// Why the last push failed.
        /// </summary>
        public string? LastFailure { get; set; } = null;

        /// <summary>
        /// False once Expo said the token is no longer valid. Pushes to it return Gone. Registering the token again makes it active.
        /// </summary>
        public bool Active { get; set; } = true;

        /// <summary>
        /// Creation time.
        /// </summary>
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Last change.
        /// </summary>
        public DateTime LastUpdateUtc { get; set; } = DateTime.UtcNow;

        #endregion
    }
}

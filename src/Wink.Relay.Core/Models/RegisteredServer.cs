namespace Wink.Relay.Core.Models
{
    using System;
    using System.Text.Json.Serialization;
    using Wink.Relay.Core.Helpers;

    /// <summary>
    /// A Wink server that registered with the relay. Its secret key is kept encrypted, because the relay needs it to check
    /// signatures, and is never returned after registration.
    /// </summary>
    public class RegisteredServer
    {
        #region Public-Members

        /// <summary>
        /// Identifier (prefix "srv_").
        /// </summary>
        public string Id { get; set; } = IdGenerator.Generate(Constants.ServerIdPrefix);

        /// <summary>
        /// Access key: "access_" and 32 letters and digits. Unique.
        /// </summary>
        public string AccessKey { get; set; } = String.Empty;

        /// <summary>
        /// Secret key, encrypted with the relay's key. Never serialized.
        /// </summary>
        [JsonIgnore]
        public string? SecretEncrypted { get; set; } = null;

        /// <summary>
        /// Last four characters of the secret key.
        /// </summary>
        public string? SecretLastFour { get; set; } = null;

        /// <summary>
        /// The secret key before the last rotation, encrypted. Works until <see cref="PreviousSecretExpiresUtc"/>. Never serialized.
        /// </summary>
        [JsonIgnore]
        public string? PreviousSecretEncrypted { get; set; } = null;

        /// <summary>
        /// When the previous secret key stops working. Null when there is none.
        /// </summary>
        public DateTime? PreviousSecretExpiresUtc { get; set; } = null;

        /// <summary>
        /// Name the server sent, for example "Wink 0.2.0".
        /// </summary>
        public string Name { get; set; } = String.Empty;

        /// <summary>
        /// Version the server sent.
        /// </summary>
        public string? Version { get; set; } = null;

        /// <summary>
        /// Address the server registered from.
        /// </summary>
        public string? SourceIp { get; set; } = null;

        /// <summary>
        /// Last signed request, updated at most once a minute.
        /// </summary>
        public DateTime? LastUsedUtc { get; set; } = null;

        /// <summary>
        /// Address of the last signed request.
        /// </summary>
        public string? LastSourceIp { get; set; } = null;

        /// <summary>
        /// False when the publisher disabled the server. A disabled server gets 401 with the error ServerDisabled.
        /// </summary>
        public bool Active { get; set; } = true;

        /// <summary>
        /// Why the publisher disabled the server.
        /// </summary>
        public string? DisabledReason { get; set; } = null;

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

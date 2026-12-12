namespace Wink.Core.Ai
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Wink.Core.Models;
    using Wink.Core.Security;
    using Wink.Core.Serialization;

    /// <summary>
    /// Encrypts the secrets of an AI connection as one JSON document. Thread safety: safe for concurrent use.
    /// </summary>
    public class AiSecretStore
    {
        #region Private-Members

        private const string _Purpose = "ai-connection-secrets";

        private readonly SecretProtector _Protector;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="protector">Encrypts the secrets.</param>
        public AiSecretStore(SecretProtector protector)
        {
            _Protector = protector ?? throw new ArgumentNullException(nameof(protector));
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Decrypt the secrets of a connection.
        /// </summary>
        /// <param name="connection">Connection.</param>
        /// <returns>Secrets by name. Empty when there are none, or when the encryption key has changed.</returns>
        public Dictionary<string, string> Read(AiConnection connection)
        {
            ArgumentNullException.ThrowIfNull(connection);
            string? json = _Protector.Unprotect(_Purpose, connection.SecretsEncrypted);
            Dictionary<string, string>? secrets = json == null ? null : WinkSerializer.Deserialize<Dictionary<string, string>>(json);
            return secrets ?? new Dictionary<string, string>(StringComparer.Ordinal);
        }

        /// <summary>
        /// Encrypt secrets into a connection.
        /// </summary>
        /// <param name="connection">Connection.</param>
        /// <param name="secrets">All secrets by name.</param>
        public void Write(AiConnection connection, Dictionary<string, string> secrets)
        {
            ArgumentNullException.ThrowIfNull(connection);
            ArgumentNullException.ThrowIfNull(secrets);
            connection.SecretsEncrypted = secrets.Count < 1 ? null : _Protector.Protect(_Purpose, WinkSerializer.Serialize(secrets));
        }

        /// <summary>
        /// Remove secrets from a message that came from a provider or program, and shorten it.
        /// </summary>
        /// <param name="connection">Connection whose secrets to remove.</param>
        /// <param name="message">Message.</param>
        /// <returns>Message that is safe to show and log.</returns>
        public string Redact(AiConnection connection, string? message)
        {
            if (String.IsNullOrWhiteSpace(message)) return String.Empty;
            string text = message.Trim();
            foreach (string secret in Read(connection).Values.Where(s => s.Length > 3).OrderByDescending(s => s.Length))
            {
                text = text.Replace(secret, "[hidden]", StringComparison.Ordinal).Replace(Uri.EscapeDataString(secret), "[hidden]", StringComparison.Ordinal);
            }

            return text.Length > 500 ? text.Substring(0, 500) + "..." : text;
        }

        #endregion
    }
}

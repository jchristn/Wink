namespace Wink.Core.Models
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json.Serialization;
    using Wink.Core.Enums;
    using Wink.Core.Helpers;

    /// <summary>
    /// A model provider or an agent harness, with what is needed to sign in to it.
    /// </summary>
    public class AiConnection
    {
        #region Public-Members

        /// <summary>
        /// Record identifier.
        /// </summary>
        public string Id
        {
            get
            {
                return _Id;
            }
            set
            {
                if (String.IsNullOrWhiteSpace(value)) throw new ArgumentNullException(nameof(Id));
                _Id = value;
            }
        }

        /// <summary>
        /// Name.
        /// </summary>
        public string Name
        {
            get
            {
                return _Name;
            }
            set
            {
                if (String.IsNullOrWhiteSpace(value)) throw new ArgumentNullException(nameof(Name));
                _Name = value.Trim();
            }
        }

        /// <summary>
        /// Whether this is an endpoint or a harness. Follows from Provider.
        /// </summary>
        public AiConnectionKindEnum Kind { get; set; } = AiConnectionKindEnum.Endpoint;

        /// <summary>
        /// Provider.
        /// </summary>
        public AiProviderEnum Provider { get; set; } = AiProviderEnum.Ollama;

        /// <summary>
        /// Model to use unless a feature names another.
        /// </summary>
        public string? Model { get; set; } = null;

        /// <summary>
        /// Whether features may use it.
        /// </summary>
        public bool Active { get; set; } = true;

        /// <summary>
        /// Settings that are not secret, by field name. GET /api/v1/ai/catalog lists the fields of each provider.
        /// </summary>
        public Dictionary<string, string> Fields { get; set; } = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>
        /// Secrets to store, by field name. Names that start with "env:" are environment variables for a harness. Leave a name out to keep what is stored, or send null to remove it. Never returned.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public Dictionary<string, string?>? Secrets { get; set; } = null;

        /// <summary>
        /// Names of the secrets that are stored.
        /// </summary>
        public List<string> SecretNames { get; set; } = new List<string>();

        /// <summary>
        /// Stored secrets, encrypted.
        /// </summary>
        [JsonIgnore]
        public string? SecretsEncrypted { get; set; } = null;

        /// <summary>
        /// Creation time.
        /// </summary>
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Time of the last change.
        /// </summary>
        public DateTime LastUpdateUtc { get; set; } = DateTime.UtcNow;

        #endregion

        #region Private-Members

        private string _Id = IdGenerator.Generate("aic_");
        private string _Name = "Unnamed";

        #endregion
    }
}

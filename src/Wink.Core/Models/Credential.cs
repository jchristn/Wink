namespace Wink.Core.Models
{
    using System;
    using System.Text.Json.Serialization;
    using Wink.Core.Helpers;

    /// <summary>
    /// An access key and secret key pair for automation, owned by one user.
    /// </summary>
    public class Credential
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
        /// Owning user identifier.
        /// </summary>
        public string UserId { get; set; } = String.Empty;

        /// <summary>
        /// Display name.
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
        /// Public access key.
        /// </summary>
        public string AccessKey { get; set; } = String.Empty;

        /// <summary>
        /// Hash of the secret key. Never serialized.
        /// </summary>
        [JsonIgnore]
        public string? SecretHash { get; set; } = null;

        /// <summary>
        /// Last four characters of the secret key.
        /// </summary>
        public string? SecretLastFour { get; set; } = null;

        /// <summary>
        /// Expiry, or null for no expiry.
        /// </summary>
        public DateTime? ExpiresUtc { get; set; } = null;

        /// <summary>
        /// Last use, or null when never used.
        /// </summary>
        public DateTime? LastUsedUtc { get; set; } = null;

        /// <summary>
        /// True when the record is in effect.
        /// </summary>
        public bool Active { get; set; } = true;

        /// <summary>
        /// True when the record cannot be deleted through the API.
        /// </summary>
        public bool IsProtected { get; set; } = false;

        /// <summary>
        /// When the record was created.
        /// </summary>
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// When the record was last changed.
        /// </summary>
        public DateTime LastUpdateUtc { get; set; } = DateTime.UtcNow;

        #endregion

        #region Private-Members

        private string _Id = IdGenerator.Generate("crd_");
        private string _Name = "Unnamed";

        #endregion
    }
}

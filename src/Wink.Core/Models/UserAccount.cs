namespace Wink.Core.Models
{
    using System;
    using System.Text.Json.Serialization;
    using Wink.Core.Helpers;

    /// <summary>
    /// A person who signs in to Wink.
    /// </summary>
    public class UserAccount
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
        /// Email address, unique, stored in lower case.
        /// </summary>
        public string Email
        {
            get
            {
                return _Email;
            }
            set
            {
                if (String.IsNullOrWhiteSpace(value)) throw new ArgumentNullException(nameof(Email));
                _Email = value.Trim();
            }
        }

        /// <summary>
        /// First name.
        /// </summary>
        public string? FirstName { get; set; } = null;

        /// <summary>
        /// Last name.
        /// </summary>
        public string? LastName { get; set; } = null;

        /// <summary>
        /// Salted password hash. Never serialized.
        /// </summary>
        [JsonIgnore]
        public string? PasswordHash { get; set; } = null;

        /// <summary>
        /// True while the user still has the password Wink created it with.
        /// </summary>
        public bool PasswordIsDefault { get; set; } = false;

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

        /// <summary>
        /// New password. Accepted on create and update, and never returned. Null leaves the password unchanged.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Password { get; set; } = null;

        #endregion

        #region Private-Members

        private string _Id = IdGenerator.Generate("usr_");
        private string _Email = "user@example.com";

        #endregion
    }
}

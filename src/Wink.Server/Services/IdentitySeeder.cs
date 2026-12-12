namespace Wink.Server.Services
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Wink.Core;
    using Wink.Core.Database;
    using Wink.Core.Models;
    using Wink.Core.Requests;
    using Wink.Core.Responses;
    using Wink.Core.Security;

    /// <summary>
    /// Creates the first user in an empty database.
    /// </summary>
    public class IdentitySeeder
    {
        #region Public-Members

        /// <summary>
        /// Environment variable for the first user's email address.
        /// </summary>
        public const string AdminEmailVariable = "WINK_ADMIN_EMAIL";

        /// <summary>
        /// Environment variable for the first user's password.
        /// </summary>
        public const string AdminPasswordVariable = "WINK_ADMIN_PASSWORD";

        /// <summary>
        /// Email address of the first user when none is given.
        /// </summary>
        public const string DefaultAdminEmail = "admin@wink";

        /// <summary>
        /// Password of the first user when none is given. Clients ask for a new one until it is changed.
        /// </summary>
        public const string DefaultAdminPassword = "password";

        #endregion

        #region Private-Members

        private readonly DatabaseDriverBase _Database;
        private readonly LoggingModule _Logging;
        private readonly Func<string, string?> _Environment;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="logging">Log.</param>
        /// <param name="environment">Reads an environment variable.</param>
        public IdentitySeeder(DatabaseDriverBase database, LoggingModule logging, Func<string, string?> environment)
        {
            _Database = database ?? throw new ArgumentNullException(nameof(database));
            _Logging = logging ?? throw new ArgumentNullException(nameof(logging));
            _Environment = environment ?? throw new ArgumentNullException(nameof(environment));
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Create the first user when there is none. Safe to run at every start.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task SeedAsync(CancellationToken token = default)
        {
            if (await _Database.Users.CountAsync(new UserAccountQuery(), token).ConfigureAwait(false) > 0) return;

            string? email = _Environment(AdminEmailVariable);
            string? password = _Environment(AdminPasswordVariable);
            bool isDefault = String.IsNullOrWhiteSpace(password) || password == DefaultAdminPassword;
            UserAccount user = new UserAccount
            {
                Email = (String.IsNullOrWhiteSpace(email) ? DefaultAdminEmail : email).Trim().ToLowerInvariant(),
                FirstName = "Wink",
                LastName = "Administrator",
                PasswordHash = SecretHasher.HashPassword(isDefault ? DefaultAdminPassword : password!),
                PasswordIsDefault = isDefault,
                IsProtected = true
            };
            await _Database.Users.CreateAsync(user, token).ConfigureAwait(false);
            _Logging.Alert("[Seeder] created the user " + user.Email + (isDefault ? " with the default password. Sign in and change it." : " with the password from " + AdminPasswordVariable + "."));
        }


        #endregion
    }
}

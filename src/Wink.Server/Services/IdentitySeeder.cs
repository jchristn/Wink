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
    /// Creates the first tenant and administrator in an empty database, and keeps the built-in roles up to date.
    /// </summary>
    public class IdentitySeeder
    {
        #region Public-Members

        /// <summary>
        /// Environment variable for the first administrator's email address.
        /// </summary>
        public const string AdminEmailVariable = "WINK_ADMIN_EMAIL";

        /// <summary>
        /// Environment variable for the first administrator's password.
        /// </summary>
        public const string AdminPasswordVariable = "WINK_ADMIN_PASSWORD";

        /// <summary>
        /// Email address of the first administrator when none is given.
        /// </summary>
        public const string DefaultAdminEmail = "admin@wink.local";

        #endregion

        #region Private-Members

        private readonly DatabaseDriverBase _Database;
        private readonly LoggingModule _Logging;
        private readonly string _PasswordFile;
        private readonly Func<string, string?> _Environment;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="logging">Log.</param>
        /// <param name="passwordFile">File that receives a generated password.</param>
        /// <param name="environment">Reads an environment variable.</param>
        public IdentitySeeder(DatabaseDriverBase database, LoggingModule logging, string passwordFile, Func<string, string?> environment)
        {
            _Database = database ?? throw new ArgumentNullException(nameof(database));
            _Logging = logging ?? throw new ArgumentNullException(nameof(logging));
            _PasswordFile = passwordFile ?? throw new ArgumentNullException(nameof(passwordFile));
            _Environment = environment ?? throw new ArgumentNullException(nameof(environment));
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Seed. Safe to run at every start.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task SeedAsync(CancellationToken token = default)
        {
            await RefreshRolesAsync(token).ConfigureAwait(false);
            if (await _Database.Tenants.CountAsync(new TenantQuery(), token).ConfigureAwait(false) < 1)
            {
                await _Database.Tenants.CreateAsync(new Tenant { Id = Constants.DefaultTenantId, Name = "Home", IsProtected = true }, token).ConfigureAwait(false);
            }

            if (await _Database.Users.CountAsync(new UserAccountQuery(), token).ConfigureAwait(false) > 0) return;

            string email = (_Environment(AdminEmailVariable) ?? DefaultAdminEmail).Trim().ToLowerInvariant();
            string? configured = _Environment(AdminPasswordVariable);
            bool generated = String.IsNullOrWhiteSpace(configured);
            string password = generated ? SecretHasher.GenerateSecret(20) : configured!;
            if (generated)
            {
                // Write the file first. If that fails, no administrator exists with a password nobody knows.
                WritePassword(email, password);
            }

            await _Database.Users.CreateAsync(new UserAccount
            {
                Email = email, FirstName = "Wink", LastName = "Administrator", PasswordHash = SecretHasher.HashPassword(password), IsAdmin = true, IsTenantAdmin = true, IsProtected = true
            }, token).ConfigureAwait(false);
            _Logging.Alert("[Seeder] created the administrator " + email + (generated ? ". Its password is in " + _PasswordFile + ". Sign in, change it, and delete the file." : " with the password from " + AdminPasswordVariable + "."));
        }

        #endregion

        #region Private-Methods

        private void WritePassword(string email, string password)
        {
            string? directory = Path.GetDirectoryName(Path.GetFullPath(_PasswordFile));
            if (!String.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

            FileStreamOptions options = new FileStreamOptions { Mode = FileMode.Create, Access = FileAccess.Write };
            if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            using (FileStream stream = new FileStream(_PasswordFile, options))
            {
                stream.Write(Encoding.UTF8.GetBytes("Email: " + email + "\nPassword: " + password + "\n"));
            }
        }

        private async Task RefreshRolesAsync(CancellationToken token)
        {
            foreach (Role role in BuiltInRoles.Roles())
            {
                Role? existing = await _Database.Roles.ReadAsync(role.Id, token).ConfigureAwait(false);
                if (existing == null) await _Database.Roles.CreateAsync(role, token).ConfigureAwait(false);
                else if (existing.Description != role.Description)
                {
                    existing.Description = role.Description;
                    await _Database.Roles.UpdateAsync(existing, token).ConfigureAwait(false);
                }

                List<Permission> wanted = BuiltInRoles.PermissionsFor(role.Name);
                EnumerationResult<Permission> stored = await _Database.Permissions.EnumerateAsync(new PermissionQuery { RoleId = role.Id, MaxResults = 1000 }, token).ConfigureAwait(false);
                foreach (Permission extra in stored.Objects.Where(s => !wanted.Any(w => Same(w, s))))
                {
                    await _Database.Permissions.DeleteAsync(extra.Id, token).ConfigureAwait(false);
                }

                foreach (Permission missing in wanted.Where(w => !stored.Objects.Any(s => Same(w, s))))
                {
                    await _Database.Permissions.CreateAsync(missing, token).ConfigureAwait(false);
                }
            }
        }

        private static bool Same(Permission a, Permission b)
        {
            return a.ResourceType == b.ResourceType && a.Operation == b.Operation && a.PermissionType == b.PermissionType;
        }

        #endregion
    }
}

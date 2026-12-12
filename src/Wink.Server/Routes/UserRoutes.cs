namespace Wink.Server.Routes
{
    using System;
    using System.Threading.Tasks;
    using Wink.Core.Database.Interfaces;
    using Wink.Core.Enums;
    using Wink.Core.Models;
    using Wink.Core.Requests;
    using Wink.Core.Security;
    using Wink.Server.Classes;
    using WatsonWebserver.Core;

    /// <summary>
    /// User routes.
    /// </summary>
    public class UserRoutes : ResourceRoutes<UserAccount, UserAccountQuery>
    {
        #region Private-Members

        private const int _MinimumPasswordLength = 8;

        #endregion

        #region Protected-Members

        /// <inheritdoc />
        protected override IEntityMethods<UserAccount, UserAccountQuery> Store
        {
            get
            {
                return Server.Database.Users;
            }
        }

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="server">Server context.</param>
        public UserRoutes(ServerContext server) : base(server, "users", "User", "Identity")
        {
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override void Register(RouteRegistrar routes)
        {
            RegisterRead(routes, RequestTypeEnum.Authenticated);
            routes.Add(HttpMethod.POST, BasePath, RequestTypeEnum.Authenticated, CreateAsync, Describe("createUserAccount", "Create a user", "Password is required and is never returned.", typeof(UserAccount), 201, typeof(UserAccount)));
            routes.Add(HttpMethod.PUT, BasePath + "/{id}", RequestTypeEnum.Authenticated, UpdateAsync, Describe("updateUserAccount", "Change a user", "Leave Password null to keep it. A new password, or turning the user off, ends its sessions.", typeof(UserAccount), 200, typeof(UserAccount)));
            routes.Add(HttpMethod.DELETE, BasePath + "/{id}", RequestTypeEnum.Authenticated, DeleteAsync, DescribeDelete("Deletes the user with its credentials and sessions."));
        }

        /// <summary>
        /// Set a user's password.
        /// </summary>
        /// <param name="user">User.</param>
        /// <param name="password">New password.</param>
        /// <exception cref="ArgumentException">Thrown when the password is too short.</exception>
        public static void ApplyPassword(UserAccount user, string? password)
        {
            if (user == null) throw new ArgumentNullException(nameof(user));
            if (password == null || password.Length < _MinimumPasswordLength) throw new ArgumentException("A password needs at least " + _MinimumPasswordLength + " characters.");
            if (password.Length > 256) throw new ArgumentException("A password can have at most 256 characters.");
            user.PasswordHash = SecretHasher.HashPassword(password);
            user.PasswordIsDefault = false;
        }

        #endregion

        #region Private-Methods

        private async Task CreateAsync(HttpContextBase context)
        {
            RequestContext ctx = RouteHelpers.Context(context);
            UserAccount body = RouteHelpers.Body<UserAccount>(context);
            UserAccount user = new UserAccount();
            Apply(body, user);
            await RequireUnusedEmailAsync(context, user).ConfigureAwait(false);
            ApplyPassword(user, body.Password);
            await Store.CreateAsync(user, context.Token).ConfigureAwait(false);
            AuditChange(context, ResourceTypeEnum.User, OperationTypeEnum.Create, user.Id, "Created user " + user.Email + ".");
            await RouteHelpers.JsonAsync(context, 201, user).ConfigureAwait(false);
        }

        private async Task UpdateAsync(HttpContextBase context)
        {
            RequestContext ctx = RouteHelpers.Context(context);
            UserAccount user = await FindAsync(context).ConfigureAwait(false);
            UserAccount body = RouteHelpers.Body<UserAccount>(context);
            if (user.IsProtected && !body.Active) throw ApiException.Conflict("This user is protected and must stay active.");

            Apply(body, user);
            await RequireUnusedEmailAsync(context, user).ConfigureAwait(false);
            bool newPassword = !String.IsNullOrEmpty(body.Password);
            if (newPassword) ApplyPassword(user, body.Password);
            await Store.UpdateAsync(user, context.Token).ConfigureAwait(false);
            if (newPassword || !user.Active) await Server.Database.Sessions.RevokeForUserAsync(user.Id, newPassword ? "Password changed" : "User turned off", context.Token).ConfigureAwait(false);
            AuditChange(context, ResourceTypeEnum.User, OperationTypeEnum.Update, user.Id, "Changed user " + user.Email + (newPassword ? " and set a new password." : "."));
            await RouteHelpers.JsonAsync(context, 200, user).ConfigureAwait(false);
        }

        private async Task DeleteAsync(HttpContextBase context)
        {
            RequestContext ctx = RouteHelpers.Context(context);
            UserAccount user = await FindAsync(context).ConfigureAwait(false);
            if (user.IsProtected) throw ApiException.Conflict("This user is protected and cannot be deleted.");
            if (user.Id == ctx.UserId) throw ApiException.Conflict("You cannot delete yourself.");
            await Store.DeleteAsync(user.Id, context.Token).ConfigureAwait(false);
            AuditChange(context, ResourceTypeEnum.User, OperationTypeEnum.Delete, user.Id, "Deleted user " + user.Email + ".");
            await RouteHelpers.NoContentAsync(context).ConfigureAwait(false);
        }

        private static void Apply(UserAccount body, UserAccount user)
        {
            string email = body.Email.Trim().ToLowerInvariant();
            int at = email.IndexOf('@');
            if (at < 1 || at == email.Length - 1 || email.Contains(' ')) throw new ArgumentException("'" + email + "' is not an email address.");
            user.Email = email;
            user.FirstName = body.FirstName;
            user.LastName = body.LastName;
            user.Active = body.Active;
        }

        private async Task RequireUnusedEmailAsync(HttpContextBase context, UserAccount user)
        {
            UserAccount? other = await Server.Database.Users.ReadByEmailAsync(user.Email, context.Token).ConfigureAwait(false);
            if (other != null && other.Id != user.Id) throw ApiException.Conflict("Another user already has the email address " + user.Email + ".");
        }

        #endregion
    }
}

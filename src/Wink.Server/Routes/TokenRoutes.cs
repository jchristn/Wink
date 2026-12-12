namespace Wink.Server.Routes
{
    using System;
    using System.Threading.Tasks;
    using Wink.Core.Enums;
    using Wink.Core.Models;
    using Wink.Core.Requests;
    using Wink.Core.Responses;
    using Wink.Core.Security;
    using Wink.Server.Classes;
    using WatsonWebserver.Core;
    using WatsonWebserver.Core.OpenApi;

    /// <summary>
    /// Sign-in and session routes for the caller itself.
    /// </summary>
    public class TokenRoutes
    {
        #region Private-Members

        private const string _Path = "/v1.0/token";
        private const string _Tag = "Sign-in";

        private readonly ServerContext _Server;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="server">Server context.</param>
        public TokenRoutes(ServerContext server)
        {
            _Server = server ?? throw new ArgumentNullException(nameof(server));
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Register the routes.
        /// </summary>
        /// <param name="routes">Registrar.</param>
        public void Register(RouteRegistrar routes)
        {
            routes.Add(HttpMethod.POST, _Path, RequestTypeEnum.Anonymous, SignInAsync,
                RouteRegistrar.Meta("createToken", "Sign in", _Tag, "Send details in the body, or in the headers x-email and x-password, or x-access-key and x-secret-key.")
                    .WithRequestBody(OpenApiRequestBodyMetadata.Json(OpenApiSchemaFactory.For(typeof(TokenRequest)), "Sign-in details.", false))
                    .WithResponse(201, RouteRegistrar.Json("New session.", typeof(TokenResponse)))
                    .WithResponse(401, RouteRegistrar.Error("The details are wrong."))
                    .WithResponse(429, RouteRegistrar.Error("Too many failed sign-ins.")));
            routes.Add(HttpMethod.GET, _Path, RequestTypeEnum.Authenticated, RouteHelpers.NoContentAsync,
                RouteRegistrar.Meta("validateToken", "Check the token", _Tag, "Returns 204 when the token works.").WithResponse(204, OpenApiResponseMetadata.NoContent()));
            routes.Add(HttpMethod.GET, _Path + "/details", RequestTypeEnum.Authenticated, DetailsAsync,
                RouteRegistrar.Meta("getTokenDetails", "Who am I", _Tag, "Returns the caller. PasswordIsDefault is true while the first password is in use.").WithResponse(200, RouteRegistrar.Json("Caller.", typeof(PrincipalDetails))));
            routes.Add(HttpMethod.POST, _Path + "/refresh", RequestTypeEnum.Authenticated, RefreshAsync,
                RouteRegistrar.Meta("refreshToken", "Replace the token", _Tag, "Returns a new session and ends the current one.").WithResponse(201, RouteRegistrar.Json("New session.", typeof(TokenResponse))));
            routes.Add(HttpMethod.DELETE, _Path, RequestTypeEnum.Authenticated, SignOutAsync,
                RouteRegistrar.Meta("deleteToken", "Sign out", _Tag, "Ends the current session.").WithResponse(204, OpenApiResponseMetadata.NoContent()));
            routes.Add(HttpMethod.POST, _Path + "/password", RequestTypeEnum.Authenticated, ChangePasswordAsync,
                RouteRegistrar.Meta("changePassword", "Change your password", _Tag, "Ends every session of the user, including the current one.")
                    .WithRequestBody(RouteRegistrar.Body(typeof(ChangePasswordRequest), "Passwords."))
                    .WithResponse(204, OpenApiResponseMetadata.NoContent()));
        }

        #endregion

        #region Private-Methods

        private async Task SignInAsync(HttpContextBase context)
        {
            TokenRequest request = String.IsNullOrWhiteSpace(context.Request.DataAsString) ? new TokenRequest() : RouteHelpers.Body<TokenRequest>(context);
            request.Email ??= context.Request.Headers["x-email"];
            request.Password ??= context.Request.Headers["x-password"];
            request.AccessKey ??= context.Request.Headers["x-access-key"];
            request.SecretKey ??= context.Request.Headers["x-secret-key"];
            TokenResponse response = await _Server.Authentication.SignInAsync(RouteHelpers.Context(context), request, context.Request.Useragent, context.Token).ConfigureAwait(false);
            await RouteHelpers.JsonAsync(context, 201, response).ConfigureAwait(false);
        }

        private async Task DetailsAsync(HttpContextBase context)
        {
            RequestContext ctx = RouteHelpers.Context(context);
            UserAccount? user = ctx.UserId == null ? null : await _Server.Database.Users.ReadAsync(ctx.UserId, context.Token).ConfigureAwait(false);
            PrincipalDetails details = new PrincipalDetails
            {
                PrincipalType = ctx.PrincipalType,
                PrincipalId = ctx.PrincipalId ?? String.Empty,
                PrincipalName = ctx.PrincipalName,
                Scheme = ctx.Scheme,
                SessionId = ctx.SessionId,
                ExpiresUtc = ctx.ExpiresUtc,
                PasswordIsDefault = user != null && user.PasswordIsDefault
            };
            await RouteHelpers.JsonAsync(context, 200, details).ConfigureAwait(false);
        }

        private async Task RefreshAsync(HttpContextBase context)
        {
            RequestContext ctx = RouteHelpers.Context(context);
            string? previous = ctx.SessionId;
            if (previous == null) throw new ArgumentException("Only a session token can be refreshed.");
            TokenResponse response = await _Server.Authentication.CreateSessionAsync(ctx, context.Request.Useragent, context.Token).ConfigureAwait(false);
            await _Server.Database.Sessions.RevokeAsync(previous, "Refreshed", context.Token).ConfigureAwait(false);
            await RouteHelpers.JsonAsync(context, 201, response).ConfigureAwait(false);
        }

        private async Task SignOutAsync(HttpContextBase context)
        {
            RequestContext ctx = RouteHelpers.Context(context);
            if (ctx.SessionId == null) throw new ArgumentException("There is no session to end.");
            await _Server.Database.Sessions.RevokeAsync(ctx.SessionId, "Signed out", context.Token).ConfigureAwait(false);
            _Server.Audit.Record(ctx, AuditEventTypeEnum.Logout, AuditOutcomeEnum.Success, null, ResourceTypeEnum.Session, OperationTypeEnum.Delete, ctx.SessionId);
            await RouteHelpers.NoContentAsync(context).ConfigureAwait(false);
        }

        private async Task ChangePasswordAsync(HttpContextBase context)
        {
            RequestContext ctx = RouteHelpers.Context(context);
            if (ctx.PrincipalType != PrincipalTypeEnum.User || ctx.UserId == null) throw new ArgumentException("Only a signed-in user has a password.");
            ChangePasswordRequest request = RouteHelpers.Body<ChangePasswordRequest>(context);
            UserAccount user = await _Server.Database.Users.ReadAsync(ctx.UserId, context.Token).ConfigureAwait(false) ?? throw ApiException.NotFound("User", ctx.UserId);
            if (!SecretHasher.VerifyPassword(request.CurrentPassword, user.PasswordHash)) throw ApiException.Forbidden("The current password is not correct.");

            UserRoutes.ApplyPassword(user, request.NewPassword);
            await _Server.Database.Users.UpdateAsync(user, context.Token).ConfigureAwait(false);
            await _Server.Database.Sessions.RevokeForUserAsync(user.Id, "Password changed", context.Token).ConfigureAwait(false);
            _Server.Audit.Record(ctx, AuditEventTypeEnum.IdentityChanged, AuditOutcomeEnum.Success, "Changed own password.", ResourceTypeEnum.User, OperationTypeEnum.Update, user.Id);
            await RouteHelpers.NoContentAsync(context).ConfigureAwait(false);
        }

        #endregion
    }
}

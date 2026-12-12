namespace Wink.Server.Routes
{
    using System;
    using System.Threading.Tasks;
    using Wink.Core.Database.Interfaces;
    using Wink.Core.Enums;
    using Wink.Core.Models;
    using Wink.Core.Requests;
    using Wink.Core.Responses;
    using Wink.Core.Security;
    using Wink.Server.Classes;
    using WatsonWebserver.Core;

    /// <summary>
    /// Credential routes.
    /// </summary>
    public class CredentialRoutes : ResourceRoutes<Credential, CredentialQuery>
    {
        #region Protected-Members

        /// <inheritdoc />
        protected override IEntityMethods<Credential, CredentialQuery> Store
        {
            get
            {
                return Server.Database.Credentials;
            }
        }

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="server">Server context.</param>
        public CredentialRoutes(ServerContext server) : base(server, "credentials", "Credential", "Identity")
        {
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override void Register(RouteRegistrar routes)
        {
            RegisterRead(routes, RequestTypeEnum.Authenticated);
            routes.Add(HttpMethod.POST, BasePath, RequestTypeEnum.Authenticated, CreateAsync, Describe("createCredential", "Create a credential", "The secret key is returned only once.", typeof(CredentialCreateRequest), 201, typeof(CredentialCreateResponse)));
            routes.Add(HttpMethod.PUT, BasePath + "/{id}", RequestTypeEnum.Authenticated, UpdateAsync, Describe("updateCredential", "Change a credential", "Changes the name, expiry, and active flag.", typeof(Credential), 200, typeof(Credential)));
            routes.Add(HttpMethod.DELETE, BasePath + "/{id}", RequestTypeEnum.Authenticated, DeleteAsync, DescribeDelete("Deletes the credential with its sessions."));
        }

        #endregion

        #region Private-Methods

        private async Task CreateAsync(HttpContextBase context)
        {
            RequestContext ctx = RouteHelpers.Context(context);
            CredentialCreateRequest body = RouteHelpers.Body<CredentialCreateRequest>(context);
            string userId = body.UserId ?? ctx.UserId ?? throw new ArgumentException("UserId is required.");
            UserAccount owner = await Server.Database.Users.ReadAsync(userId, context.Token).ConfigureAwait(false) ?? throw ApiException.NotFound("User", userId);


            string secret = "secret_" + SecretHasher.GenerateSecret(48);
            Credential credential = new Credential
            {
                UserId = owner.Id,
                Name = body.Name,
                AccessKey = "access_" + SecretHasher.GenerateSecret(32),
                SecretHash = SecretHasher.HashKey(secret),
                SecretLastFour = secret.Substring(secret.Length - 4),
                ExpiresUtc = body.ExpiresUtc
            };
            await Store.CreateAsync(credential, context.Token).ConfigureAwait(false);
            AuditChange(context, ResourceTypeEnum.Credential, OperationTypeEnum.Create, credential.Id, "Created credential " + credential.Name + " for " + owner.Email + ".");
            await RouteHelpers.JsonAsync(context, 201, new CredentialCreateResponse { Credential = credential, SecretKey = secret }).ConfigureAwait(false);
        }

        private async Task UpdateAsync(HttpContextBase context)
        {
            Credential credential = await FindAsync(context).ConfigureAwait(false);
            Credential body = RouteHelpers.Body<Credential>(context);
            credential.Name = body.Name;
            credential.ExpiresUtc = body.ExpiresUtc;
            credential.Active = body.Active;
            await Store.UpdateAsync(credential, context.Token).ConfigureAwait(false);
            AuditChange(context, ResourceTypeEnum.Credential, OperationTypeEnum.Update, credential.Id, "Changed credential " + credential.Name + ".");
            await RouteHelpers.JsonAsync(context, 200, credential).ConfigureAwait(false);
        }

        private async Task DeleteAsync(HttpContextBase context)
        {
            Credential credential = await FindAsync(context).ConfigureAwait(false);
            if (credential.IsProtected) throw ApiException.Conflict("This credential is protected and cannot be deleted.");
            await Store.DeleteAsync(credential.Id, context.Token).ConfigureAwait(false);
            AuditChange(context, ResourceTypeEnum.Credential, OperationTypeEnum.Delete, credential.Id, "Deleted credential " + credential.Name + ".");
            await RouteHelpers.NoContentAsync(context).ConfigureAwait(false);
        }

        #endregion
    }
}

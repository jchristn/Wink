namespace Wink.Server.Routes
{
    using System.Threading.Tasks;
    using Wink.Core.Ai;
    using Wink.Core.Database.Interfaces;
    using Wink.Core.Enums;
    using Wink.Core.Models;
    using Wink.Core.Requests;
    using Wink.Core.Responses;
    using Wink.Server.Classes;
    using WatsonWebserver.Core;

    /// <summary>
    /// Routes for AI connections and the catalog of providers.
    /// </summary>
    public class AiRoutes : ResourceRoutes<AiConnection, AiConnectionQuery>
    {
        #region Protected-Members

        /// <inheritdoc />
        protected override IEntityMethods<AiConnection, AiConnectionQuery> Store
        {
            get
            {
                return Server.Database.AiConnections;
            }
        }

        /// <inheritdoc />
        protected override string BasePath
        {
            get
            {
                return "/api/v1/ai/" + Plural;
            }
        }

        #endregion

        #region Private-Members

        private readonly AiConnectionService _Service;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="server">Server context.</param>
        public AiRoutes(ServerContext server) : base(server, "connections", "Connection", "AI")
        {
            _Service = new AiConnectionService(server.Protector);
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override void Register(RouteRegistrar routes)
        {
            routes.Add(HttpMethod.GET, "/api/v1/ai/catalog", RequestTypeEnum.Authenticated, context => RouteHelpers.JsonAsync(context, 200, AiProviderCatalog.Catalog),
                RouteRegistrar.Meta("getAiCatalog", "List AI providers", Tag, "Returns every provider and harness that a connection can use, with its fields.")
                    .WithResponse(200, RouteRegistrar.Json("Catalog.", typeof(AiCatalog))));
            RegisterRead(routes, RequestTypeEnum.Authenticated);
            routes.Add(HttpMethod.POST, BasePath, RequestTypeEnum.Authenticated, CreateAsync,
                Describe("createConnection", "Create a connection", "The catalog lists the names of Fields and Secrets for each provider. Secrets are encrypted and never returned.", typeof(AiConnection), 201, typeof(AiConnection)));
            routes.Add(HttpMethod.PUT, BasePath + "/{id}", RequestTypeEnum.Authenticated, UpdateAsync,
                Describe("updateConnection", "Change a connection", "Replaces everything except Secrets: a secret that is left out is kept, and null removes it. All secrets must be sent again when the address or the provider changes.", typeof(AiConnection), 200, typeof(AiConnection))
                    .WithResponse(404, RouteRegistrar.Error("Not found.")));
            routes.Add(HttpMethod.DELETE, BasePath + "/{id}", RequestTypeEnum.Authenticated, DeleteAsync, DescribeDelete("Deletes the connection with its secrets."));
            routes.Add(HttpMethod.POST, BasePath + "/{id}/test", RequestTypeEnum.Authenticated, TestAsync,
                RouteRegistrar.Meta("testConnection", "Test a connection", Tag, "Checks that the endpoint answers and accepts its credentials, or that the harness is installed and signed in. A failed test also returns 200, with Success false.")
                    .WithResponse(200, RouteRegistrar.Json("Result.", typeof(AiTestResult)))
                    .WithResponse(404, RouteRegistrar.Error("Not found.")));
        }

        #endregion

        #region Protected-Methods

        /// <inheritdoc />
        protected override Task<AiConnection> PrepareAsync(HttpContextBase context, AiConnection record)
        {
            return Task.FromResult(_Service.Present(record));
        }

        #endregion

        #region Private-Methods

        private async Task CreateAsync(HttpContextBase context)
        {
            AiConnection connection = _Service.Create(RouteHelpers.Body<AiConnection>(context));
            await Store.CreateAsync(connection, context.Token).ConfigureAwait(false);
            Audit(context, OperationTypeEnum.Create, connection, "Created");
            await RouteHelpers.JsonAsync(context, 201, _Service.Present(connection)).ConfigureAwait(false);
        }

        private async Task UpdateAsync(HttpContextBase context)
        {
            AiConnection connection = await FindAsync(context).ConfigureAwait(false);
            _Service.Update(connection, RouteHelpers.Body<AiConnection>(context));
            await Store.UpdateAsync(connection, context.Token).ConfigureAwait(false);
            Audit(context, OperationTypeEnum.Update, connection, "Changed");
            await RouteHelpers.JsonAsync(context, 200, _Service.Present(connection)).ConfigureAwait(false);
        }

        private async Task DeleteAsync(HttpContextBase context)
        {
            AiConnection connection = await FindAsync(context).ConfigureAwait(false);
            await Store.DeleteAsync(connection.Id, context.Token).ConfigureAwait(false);
            Audit(context, OperationTypeEnum.Delete, connection, "Deleted");
            await RouteHelpers.NoContentAsync(context).ConfigureAwait(false);
        }

        private async Task TestAsync(HttpContextBase context)
        {
            AiConnection connection = await FindAsync(context).ConfigureAwait(false);
            await RouteHelpers.JsonAsync(context, 200, await _Service.TestAsync(connection, context.Token).ConfigureAwait(false)).ConfigureAwait(false);
        }

        private void Audit(HttpContextBase context, OperationTypeEnum operation, AiConnection connection, string verb)
        {
            Server.Audit.Record(RouteHelpers.Context(context), AuditEventTypeEnum.SettingsChanged, AuditOutcomeEnum.Success, verb + " AI connection " + connection.Name + ".", ResourceTypeEnum.AiConnection, operation, connection.Id);
        }

        #endregion
    }
}

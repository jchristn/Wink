namespace Wink.Relay.Server.Routes
{
    using System;
    using System.Collections.Generic;
    using System.Threading.Tasks;
    using Wink.Relay.Core.Database.Interfaces;
    using Wink.Relay.Core.Enums;
    using Wink.Relay.Core.Exceptions;
    using Wink.Relay.Core.Models;
    using Wink.Relay.Core.Requests;
    using Wink.Relay.Core.Responses;
    using Wink.Relay.Server.Classes;
    using WatsonWebserver.Core;

    /// <summary>
    /// The publisher's view of registered servers: list, read with counts, disable or enable, and delete.
    /// </summary>
    public class AdminServerRoutes : ResourceRoutes<RegisteredServer, ServerQuery>
    {
        #region Protected-Members

        /// <inheritdoc />
        protected override IEntityMethods<RegisteredServer, ServerQuery> Store
        {
            get
            {
                return Server.Database.Servers;
            }
        }

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="relay">Relay context.</param>
        public AdminServerRoutes(RelayContext relay) : base(relay, "servers", "Server", "Admin")
        {
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override void Register(RouteRegistrar routes)
        {
            routes.Add(HttpMethod.GET, BasePath, RequestTypeEnum.Admin, async context =>
                await RouteHelpers.JsonAsync(context, 200, await Store.EnumerateAsync(QueryBinder.Bind<ServerQuery>(context), context.Token).ConfigureAwait(false)).ConfigureAwait(false),
                QueryBinder.Describe(typeof(ServerQuery), RouteRegistrar.Meta("listServers", "List servers", Tag, "Returns one page. Search matches the name and the identifier."))
                    .WithResponse(200, RouteRegistrar.Json("Page.", typeof(EnumerationResult<RegisteredServer>))));
            routes.Add(HttpMethod.POST, BasePath + "/enumerate", RequestTypeEnum.Admin, async context =>
                await RouteHelpers.JsonAsync(context, 200, await Store.EnumerateAsync(RouteHelpers.Body<ServerQuery>(context), context.Token).ConfigureAwait(false)).ConfigureAwait(false),
                RouteRegistrar.Meta("enumerateServers", "List servers with a query in the body", Tag, "Returns one page.")
                    .WithRequestBody(RouteRegistrar.Body(typeof(ServerQuery), "Paging and filters."))
                    .WithResponse(200, RouteRegistrar.Json("Page.", typeof(EnumerationResult<RegisteredServer>))));
            routes.Add(HttpMethod.GET, BasePath + "/{id}", RequestTypeEnum.Admin, GetAsync,
                RouteRegistrar.Meta("getServer", "Get a server", Tag, "The server with device counts and pushes in the last hour and day.")
                    .WithResponse(200, RouteRegistrar.Json("Server.", typeof(ServerDetails)))
                    .WithResponse(404, RouteRegistrar.Error("Not found.")));
            routes.Add(HttpMethod.PUT, BasePath + "/{id}", RequestTypeEnum.Admin, UpdateAsync,
                Describe("updateServer", "Disable or enable a server", "A disabled server gets 401 ServerDisabled with the reason on every call.", typeof(ServerUpdateRequest), 200, typeof(ServerDetails))
                    .WithResponse(404, RouteRegistrar.Error("Not found.")));
            routes.Add(HttpMethod.DELETE, BasePath + "/{id}", RequestTypeEnum.Admin, DeleteAsync, DescribeDelete("Deletes the server and its devices."));
        }

        #endregion

        #region Private-Methods

        private async Task GetAsync(HttpContextBase context)
        {
            RegisteredServer server = await FindAsync(context).ConfigureAwait(false);
            await RouteHelpers.JsonAsync(context, 200, await Server.Servers.DetailsAsync(server, context.Token).ConfigureAwait(false)).ConfigureAwait(false);
        }

        private async Task UpdateAsync(HttpContextBase context)
        {
            RegisteredServer server = await FindAsync(context).ConfigureAwait(false);
            ServerUpdateRequest request = RouteHelpers.Body<ServerUpdateRequest>(context);
            if (request.DisabledReason != null && request.DisabledReason.Length > 512)
                throw new RequestValidationException(new List<string> { "DisabledReason must be at most 512 characters." });

            server.Active = request.Active;
            server.DisabledReason = server.Active ? null : (String.IsNullOrWhiteSpace(request.DisabledReason) ? server.DisabledReason : request.DisabledReason.Trim());
            await Store.UpdateAsync(server, context.Token).ConfigureAwait(false);
            Server.Audit.Record(RouteHelpers.Context(context), AuditEventTypeEnum.ServerChanged, AuditResultEnum.Success, server.Active ? "Enabled." : "Disabled.", server.Id);
            await RouteHelpers.JsonAsync(context, 200, await Server.Servers.DetailsAsync(server, context.Token).ConfigureAwait(false)).ConfigureAwait(false);
        }

        private async Task DeleteAsync(HttpContextBase context)
        {
            RegisteredServer server = await FindAsync(context).ConfigureAwait(false);
            await Store.DeleteAsync(server.Id, context.Token).ConfigureAwait(false);
            Server.Audit.Record(RouteHelpers.Context(context), AuditEventTypeEnum.ServerDeleted, AuditResultEnum.Success, "Deleted by the publisher.", server.Id);
            await RouteHelpers.NoContentAsync(context).ConfigureAwait(false);
        }

        #endregion
    }
}

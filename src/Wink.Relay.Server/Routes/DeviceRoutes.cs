namespace Wink.Relay.Server.Routes
{
    using System;
    using System.Threading.Tasks;
    using Wink.Relay.Core.Models;
    using Wink.Relay.Core.Requests;
    using Wink.Relay.Core.Responses;
    using Wink.Relay.Core.Services;
    using Wink.Relay.Server.Classes;
    using WatsonWebserver.Core;
    using WatsonWebserver.Core.OpenApi;

    /// <summary>
    /// Routes for a server's phones. A server sees and changes only its own devices; another server's device is not found.
    /// </summary>
    public class DeviceRoutes
    {
        #region Private-Members

        private const string _Tag = "Devices";

        private readonly RelayContext _Relay;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="relay">Relay context.</param>
        /// <exception cref="ArgumentNullException">Thrown when relay is null.</exception>
        public DeviceRoutes(RelayContext relay)
        {
            _Relay = relay ?? throw new ArgumentNullException(nameof(relay));
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Register the routes.
        /// </summary>
        /// <param name="routes">Registrar.</param>
        public void Register(RouteRegistrar routes)
        {
            routes.Add(HttpMethod.POST, "/v1.0/devices", RequestTypeEnum.Server, RegisterAsync,
                RouteRegistrar.Meta("registerDevice", "Register a phone", _Tag, "Stores an Expo push token for this server. Registering the same token again returns the same device and makes it active.")
                    .WithRequestBody(RouteRegistrar.Body(typeof(DeviceRegisterRequest), "Platform and Expo push token."))
                    .WithResponse(201, RouteRegistrar.Json("New device.", typeof(RelayDevice)))
                    .WithResponse(200, RouteRegistrar.Json("The token was already registered.", typeof(RelayDevice)))
                    .WithResponse(400, RouteRegistrar.Error("The token is not an Expo push token."))
                    .WithResponse(409, RouteRegistrar.Error("The server has the most devices allowed.")));
            routes.Add(HttpMethod.GET, "/v1.0/devices", RequestTypeEnum.Server, context => EnumerateAsync(context, QueryBinder.Bind<DeviceQuery>(context)),
                QueryBinder.Describe(typeof(DeviceQuery), RouteRegistrar.Meta("listDevices", "List this server's devices", _Tag, "Returns one page. Tokens are never returned."))
                    .WithResponse(200, RouteRegistrar.Json("Page.", typeof(EnumerationResult<RelayDevice>))));
            routes.Add(HttpMethod.POST, "/v1.0/devices/enumerate", RequestTypeEnum.Server, context => EnumerateAsync(context, RouteHelpers.Body<DeviceQuery>(context)),
                RouteRegistrar.Meta("enumerateDevices", "List this server's devices with a query in the body", _Tag, "Returns one page. Takes the same filters as the GET route.")
                    .WithRequestBody(RouteRegistrar.Body(typeof(DeviceQuery), "Paging and filters."))
                    .WithResponse(200, RouteRegistrar.Json("Page.", typeof(EnumerationResult<RelayDevice>))));
            routes.Add(HttpMethod.DELETE, "/v1.0/devices/{id}", RequestTypeEnum.Server, DeleteAsync,
                RouteRegistrar.Meta("deleteDevice", "Remove a phone", _Tag, "Deletes one of this server's devices.")
                    .WithResponse(204, OpenApiResponseMetadata.NoContent())
                    .WithResponse(404, RouteRegistrar.Error("This server has no such device.")));
        }

        #endregion

        #region Private-Methods

        private async Task RegisterAsync(HttpContextBase context)
        {
            RequestContext ctx = RouteHelpers.Context(context);
            DeviceRegisterResult result = await _Relay.Devices.RegisterAsync(ctx.Server!.Id, RouteHelpers.Body<DeviceRegisterRequest>(context), context.Token).ConfigureAwait(false);
            await RouteHelpers.JsonAsync(context, result.Created ? 201 : 200, result.Device).ConfigureAwait(false);
        }

        private async Task EnumerateAsync(HttpContextBase context, DeviceQuery query)
        {
            query.ServerId = RouteHelpers.Context(context).Server!.Id;
            await RouteHelpers.JsonAsync(context, 200, await _Relay.Database.Devices.EnumerateAsync(query, context.Token).ConfigureAwait(false)).ConfigureAwait(false);
        }

        private async Task DeleteAsync(HttpContextBase context)
        {
            await _Relay.Devices.DeleteAsync(RouteHelpers.Context(context).Server!.Id, RouteHelpers.Param(context, "id") ?? String.Empty, context.Token).ConfigureAwait(false);
            await RouteHelpers.NoContentAsync(context).ConfigureAwait(false);
        }

        #endregion
    }
}

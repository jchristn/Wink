namespace Wink.Relay.Server.Routes
{
    using System;
    using System.Threading.Tasks;
    using Wink.Relay.Core.Enums;
    using Wink.Relay.Core.Exceptions;
    using Wink.Relay.Core.Models;
    using Wink.Relay.Core.Requests;
    using Wink.Relay.Core.Responses;
    using Wink.Relay.Core.Services;
    using Wink.Relay.Server.Classes;
    using WatsonWebserver.Core;
    using WatsonWebserver.Core.OpenApi;

    /// <summary>
    /// Routes a Wink server uses for itself: register, read, rotate the secret key, and leave.
    /// </summary>
    public class ServerRoutes
    {
        #region Private-Members

        private const string _Tag = "Servers";

        private readonly RelayContext _Relay;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="relay">Relay context.</param>
        /// <exception cref="ArgumentNullException">Thrown when relay is null.</exception>
        public ServerRoutes(RelayContext relay)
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
            routes.Add(HttpMethod.POST, "/v1.0/servers", RequestTypeEnum.Anonymous, RegisterAsync,
                RouteRegistrar.Meta("registerServer", "Register a Wink server", _Tag, "Needs no authentication. Returns the access key and the secret key; the secret key is shown only here. Limited per address.")
                    .WithRequestBody(RouteRegistrar.Body(typeof(ServerRegisterRequest), "Name and version."))
                    .WithResponse(201, RouteRegistrar.Json("Registered.", typeof(ServerRegisterResponse)))
                    .WithResponse(400, RouteRegistrar.Error("The body is not valid."))
                    .WithResponse(429, RouteRegistrar.Error("Too many registrations from this address. See Retry-After.")));
            routes.Add(HttpMethod.GET, "/v1.0/servers/self", RequestTypeEnum.Server, SelfAsync,
                RouteRegistrar.Meta("getSelf", "Get this server", _Tag, "The calling server's record and device counts, without secrets.")
                    .WithResponse(200, RouteRegistrar.Json("Server.", typeof(ServerSelfResponse))));
            routes.Add(HttpMethod.POST, "/v1.0/servers/self/rotate", RequestTypeEnum.Server, RotateAsync,
                RouteRegistrar.Meta("rotateSecret", "Rotate the secret key", _Tag, "Returns a new secret key, shown only here. The previous one keeps working for Security.RotationGraceSeconds.")
                    .WithResponse(200, RouteRegistrar.Json("New secret key.", typeof(ServerRotateResponse))));
            routes.Add(HttpMethod.DELETE, "/v1.0/servers/self", RequestTypeEnum.Server, DeleteAsync,
                RouteRegistrar.Meta("deleteSelf", "Leave the relay", _Tag, "Deletes this server and its devices.")
                    .WithResponse(204, OpenApiResponseMetadata.NoContent()));
        }

        #endregion

        #region Private-Methods

        private async Task RegisterAsync(HttpContextBase context)
        {
            RequestContext ctx = RouteHelpers.Context(context);
            ServerRegisterRequest request = RouteHelpers.Body<ServerRegisterRequest>(context);
            ServerRegistration registration;
            try
            {
                registration = await _Relay.Servers.RegisterAsync(request, ctx.SourceIp, context.Token).ConfigureAwait(false);
            }
            catch (RelayRequestException ex) when (ex.StatusCode == 429)
            {
                _Relay.Audit.Record(ctx, AuditEventTypeEnum.RegistrationLimited, AuditResultEnum.Failure, "Registration limit reached for this address.");
                throw;
            }

            ctx.PrincipalId = registration.Server.Id;
            ctx.PrincipalName = registration.Server.Name;
            _Relay.Audit.Record(ctx, AuditEventTypeEnum.ServerRegistered, AuditResultEnum.Success, "Version " + (registration.Server.Version ?? "unknown"), registration.Server.Id);
            _Relay.Logging.Info("[Servers] registered " + registration.Server.Id + " from " + (ctx.SourceIp ?? "unknown"));
            context.Response.Headers["Location"] = "/v1.0/servers/self";
            await RouteHelpers.JsonAsync(context, 201, registration.Response).ConfigureAwait(false);
        }

        private async Task SelfAsync(HttpContextBase context)
        {
            RegisteredServer server = RouteHelpers.Context(context).Server!;
            await RouteHelpers.JsonAsync(context, 200, await _Relay.Servers.DescribeAsync(server, context.Token).ConfigureAwait(false)).ConfigureAwait(false);
        }

        private async Task RotateAsync(HttpContextBase context)
        {
            RequestContext ctx = RouteHelpers.Context(context);
            ServerRotateResponse response = await _Relay.Servers.RotateAsync(ctx.Server!, context.Token).ConfigureAwait(false);
            _Relay.Audit.Record(ctx, AuditEventTypeEnum.ServerRotated, AuditResultEnum.Success, "Previous secret key works until " + response.PreviousSecretExpiresUtc.ToString("o"), ctx.Server!.Id);
            await RouteHelpers.JsonAsync(context, 200, response).ConfigureAwait(false);
        }

        private async Task DeleteAsync(HttpContextBase context)
        {
            RequestContext ctx = RouteHelpers.Context(context);
            await _Relay.Database.Servers.DeleteAsync(ctx.Server!.Id, context.Token).ConfigureAwait(false);
            _Relay.Audit.Record(ctx, AuditEventTypeEnum.ServerDeleted, AuditResultEnum.Success, "Deleted by the server itself.", ctx.Server.Id);
            await RouteHelpers.NoContentAsync(context).ConfigureAwait(false);
        }

        #endregion
    }
}

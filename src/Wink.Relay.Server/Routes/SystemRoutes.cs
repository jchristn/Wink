namespace Wink.Relay.Server.Routes
{
    using System;
    using System.Threading.Tasks;
    using Wink.Relay.Core.Responses;
    using Wink.Relay.Server.Classes;
    using WatsonWebserver.Core;
    using WatsonWebserver.Core.OpenApi;

    /// <summary>
    /// Health routes. They need no authentication.
    /// </summary>
    public class SystemRoutes
    {
        #region Private-Members

        private const string _Tag = "System";

        private readonly RelayContext _Relay;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="relay">Relay context.</param>
        /// <exception cref="ArgumentNullException">Thrown when relay is null.</exception>
        public SystemRoutes(RelayContext relay)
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
            routes.Add(HttpMethod.HEAD, "/", RequestTypeEnum.Anonymous, HeadAsync,
                RouteRegistrar.Meta("headRoot", "Check that the relay is up", _Tag, "Answers 200 with no body.").WithResponse(200, OpenApiResponseMetadata.Create("Up.")));
            routes.Add(HttpMethod.GET, "/", RequestTypeEnum.Anonymous, HealthAsync,
                RouteRegistrar.Meta("getRoot", "Relay health", _Tag, "Same as GET /v1.0/api/health.").WithResponse(200, RouteRegistrar.Json("Health.", typeof(HealthResponse))));
            routes.Add(HttpMethod.GET, "/v1.0/api/health", RequestTypeEnum.Anonymous, HealthAsync,
                RouteRegistrar.Meta("getHealth", "Relay health", _Tag, "Status, version, and uptime. Says nothing about servers or devices.").WithResponse(200, RouteRegistrar.Json("Health.", typeof(HealthResponse))));
        }

        #endregion

        #region Private-Methods

        private async Task HeadAsync(HttpContextBase context)
        {
            context.Response.StatusCode = 200;
            await context.Response.Send(context.Token).ConfigureAwait(false);
        }

        private async Task HealthAsync(HttpContextBase context)
        {
            HealthResponse health = new HealthResponse
            {
                Status = "Healthy",
                Version = ServerVersion.Value,
                StartedUtc = _Relay.StartedUtc,
                UptimeSeconds = (long)(DateTime.UtcNow - _Relay.StartedUtc).TotalSeconds
            };

            await RouteHelpers.JsonAsync(context, 200, health).ConfigureAwait(false);
        }

        #endregion
    }
}

namespace Wink.Server.Routes
{
    using System;
    using System.Threading.Tasks;
    using Wink.Core.Enums;
    using Wink.Core.Requests;
    using Wink.Core.Responses;
    using Wink.Core.Settings;
    using Wink.Server.Classes;
    using WatsonWebserver.Core;

    /// <summary>
    /// Routes for the Wink notification relay, which carries alerts to the Wink app.
    /// The relay is not part of this build: the status comes from the settings, and registering returns 503.
    /// </summary>
    public class RelayRoutes
    {
        #region Public-Members

        /// <summary>
        /// Message when the relay cannot be reached from this build.
        /// </summary>
        public const string NotAvailable = "The relay is not available in this build";

        #endregion

        #region Private-Members

        private const string _Tag = "Alerts";
        private const string _BasePath = "/api/v1/notifications/relay";

        private readonly ServerContext _Server;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="server">Server context.</param>
        /// <exception cref="ArgumentNullException">Thrown when server is null.</exception>
        public RelayRoutes(ServerContext server)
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
            routes.Add(HttpMethod.GET, _BasePath, RequestTypeEnum.Authenticated, StatusAsync,
                RouteRegistrar.Meta("getRelayStatus", "Get the relay status", _Tag, "Whether the relay is on and this server is registered with it, and how many phones it knows.")
                    .WithResponse(200, RouteRegistrar.Json("Status.", typeof(RelayStatus))));
            routes.Add(HttpMethod.POST, _BasePath + "/register", RequestTypeEnum.Authenticated, RegisterAsync,
                RouteRegistrar.Meta("registerRelay", "Register with the relay", _Tag, "Registers this server with the relay and stores the credential. Idempotent.")
                    .WithResponse(200, RouteRegistrar.Json("Status.", typeof(RelayStatus)))
                    .WithResponse(503, RouteRegistrar.Error(NotAvailable + ".")));
            routes.Add(HttpMethod.DELETE, _BasePath + "/register", RequestTypeEnum.Authenticated, ForgetAsync,
                RouteRegistrar.Meta("forgetRelay", "Leave the relay", _Tag, "Tells the relay to forget this server and its phones, and clears the credential.")
                    .WithResponse(200, RouteRegistrar.Json("Status.", typeof(RelayStatus)))
                    .WithResponse(503, RouteRegistrar.Error(NotAvailable + ".")));
        }

        #endregion

        #region Private-Methods

        private async Task StatusAsync(HttpContextBase context)
        {
            NotificationRelaySettings relay = _Server.Settings.Notifications.Relay;
            long devices = await _Server.Database.NotificationDevices.CountAsync(new NotificationDeviceQuery { RelayRegistered = true }, context.Token).ConfigureAwait(false);
            RelayStatus status = new RelayStatus
            {
                Enabled = relay.Enable,
                Url = relay.Url,
                Registered = !String.IsNullOrEmpty(relay.AccessKey),
                // RELAY-INTEGRATION: fill ServerId, LastContactUtc, and LastError from the relay client.
                ServerId = null,
                LastContactUtc = null,
                LastError = null,
                DeviceCount = devices
            };
            await RouteHelpers.JsonAsync(context, 200, status).ConfigureAwait(false);
        }

        private Task RegisterAsync(HttpContextBase context)
        {
            // RELAY-INTEGRATION: register with the relay, store the credential with SettingsManager.SetRelayCredentialAsync,
            // write an audit record, and return the status.
            throw new ApiException(ApiErrorEnum.ServiceUnavailable, 503, NotAvailable);
        }

        private Task ForgetAsync(HttpContextBase context)
        {
            // RELAY-INTEGRATION: tell the relay to forget this server, clear the credential with
            // SettingsManager.SetRelayCredentialAsync(null, null), write an audit record, and return the status.
            throw new ApiException(ApiErrorEnum.ServiceUnavailable, 503, NotAvailable);
        }

        #endregion
    }
}

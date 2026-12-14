namespace Wink.Relay.Server.Routes
{
    using System;
    using System.Threading.Tasks;
    using Wink.Relay.Core.Enums;
    using Wink.Relay.Core.Responses;
    using Wink.Relay.Core.Settings;
    using Wink.Relay.Server.Classes;
    using WatsonWebserver.Core;

    /// <summary>
    /// Settings and restart routes, for the publisher.
    /// </summary>
    public class SettingsRoutes
    {
        #region Private-Members

        private const string _Tag = "Settings";

        private readonly RelayContext _Relay;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="relay">Relay context.</param>
        /// <exception cref="ArgumentNullException">Thrown when relay is null.</exception>
        public SettingsRoutes(RelayContext relay)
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
            routes.Add(HttpMethod.GET, "/v1.0/settings", RequestTypeEnum.Admin, GetAsync,
                RouteRegistrar.Meta("getSettings", "Get settings", _Tag, "Secrets are masked. Fields says which values need a restart, are secret, are read-only, or come from the environment.")
                    .WithResponse(200, RouteRegistrar.Json("Settings.", typeof(RelaySettingsResponse))));
            routes.Add(HttpMethod.PUT, "/v1.0/settings", RequestTypeEnum.Admin, PutAsync,
                RouteRegistrar.Meta("updateSettings", "Change settings", _Tag, "Send the whole object. Send masked secrets back unchanged to keep them.")
                    .WithRequestBody(RouteRegistrar.Body(typeof(RelaySettings), "Settings."))
                    .WithResponse(200, RouteRegistrar.Json("Saved settings.", typeof(RelaySettingsResponse)))
                    .WithResponse(400, RouteRegistrar.Error("A value is not valid.")));
            routes.Add(HttpMethod.POST, "/v1.0/restart", RequestTypeEnum.Admin, RestartAsync,
                RouteRegistrar.Meta("restartRelay", "Restart the relay", _Tag, "The process exits after it answers. Docker starts it again.")
                    .WithResponse(202, RouteRegistrar.Json("Accepted.", typeof(RestartResponse))));
        }

        #endregion

        #region Private-Methods

        private async Task GetAsync(HttpContextBase context)
        {
            await RouteHelpers.JsonAsync(context, 200, _Relay.SettingsManager.GetMasked()).ConfigureAwait(false);
        }

        private async Task PutAsync(HttpContextBase context)
        {
            RelaySettingsResponse saved = await _Relay.SettingsManager.UpdateAsync(RouteHelpers.Body<RelaySettings>(context), context.Token).ConfigureAwait(false);
            _Relay.Audit.Record(RouteHelpers.Context(context), AuditEventTypeEnum.SettingsChanged, AuditResultEnum.Success, saved.RestartRequired ? "Needs a restart." : null);
            await RouteHelpers.JsonAsync(context, 200, saved).ConfigureAwait(false);
        }

        private async Task RestartAsync(HttpContextBase context)
        {
            _Relay.Audit.Record(RouteHelpers.Context(context), AuditEventTypeEnum.ServerRestart, AuditResultEnum.Success, null);
            await RouteHelpers.JsonAsync(context, 202, new RestartResponse()).ConfigureAwait(false);
            _Relay.Logging.Alert("[Settings] restart requested by the publisher");
            _ = Task.Run(async () =>
            {
                await Task.Delay(250).ConfigureAwait(false);
                _Relay.RequestRestart?.Invoke();
            });
        }

        #endregion
    }
}

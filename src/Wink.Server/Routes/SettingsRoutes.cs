namespace Wink.Server.Routes
{
    using System;
    using System.Threading.Tasks;
    using Wink.Core.Enums;
    using Wink.Core.Responses;
    using Wink.Core.Settings;
    using Wink.Server.Classes;
    using WatsonWebserver.Core;

    /// <summary>
    /// Settings and restart routes, for system administrators.
    /// </summary>
    public class SettingsRoutes
    {
        #region Private-Members

        private const string _Tag = "Settings";

        private readonly ServerContext _Server;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="server">Server context.</param>
        public SettingsRoutes(ServerContext server)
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
            routes.Add(HttpMethod.GET, "/v1.0/settings", RequestTypeEnum.Authenticated, GetAsync,
                RouteRegistrar.Meta("getSettings", "Get settings", _Tag, "Secrets are masked. Fields says which values need a restart, are secret, are read-only, or come from the environment.")
                    .WithResponse(200, RouteRegistrar.Json("Settings.", typeof(SettingsResponse))));
            routes.Add(HttpMethod.PUT, "/v1.0/settings", RequestTypeEnum.Authenticated, PutAsync,
                RouteRegistrar.Meta("updateSettings", "Change settings", _Tag, "Send the whole object. Send masked secrets back unchanged to keep them. Cameras restart when recording or motion settings change.")
                    .WithRequestBody(RouteRegistrar.Body(typeof(WinkSettings), "Settings."))
                    .WithResponse(200, RouteRegistrar.Json("Saved settings.", typeof(SettingsResponse)))
                    .WithResponse(400, RouteRegistrar.Error("A value is not valid.")));
            routes.Add(HttpMethod.POST, "/v1.0/restart", RequestTypeEnum.Authenticated, RestartAsync,
                RouteRegistrar.Meta("restartServer", "Restart the server", _Tag, "The process exits after it answers. Docker or the service manager starts it again.")
                    .WithResponse(202, RouteRegistrar.Json("Accepted.", typeof(RestartResponse))));
        }

        #endregion

        #region Private-Methods

        private async Task GetAsync(HttpContextBase context)
        {
            await RouteHelpers.JsonAsync(context, 200, _Server.SettingsManager.GetMasked()).ConfigureAwait(false);
        }

        private async Task PutAsync(HttpContextBase context)
        {
            string before = CameraSettings(_Server.Settings);
            SettingsResponse saved = await _Server.SettingsManager.UpdateAsync(RouteHelpers.Body<WinkSettings>(context), context.Token).ConfigureAwait(false);
            _Server.Discovery.SearchSoon();
            _Server.Audit.Record(RouteHelpers.Context(context), AuditEventTypeEnum.SettingsChanged, AuditOutcomeEnum.Success, saved.RestartRequired ? "Needs a restart." : null, ResourceTypeEnum.System, OperationTypeEnum.Admin);
            if (before != CameraSettings(_Server.Settings)) await _Server.Cameras.RestartAllAsync(context.Token).ConfigureAwait(false);
            await RouteHelpers.JsonAsync(context, 200, saved).ConfigureAwait(false);
        }

        private async Task RestartAsync(HttpContextBase context)
        {
            _Server.Audit.Record(RouteHelpers.Context(context), AuditEventTypeEnum.ServerRestart, AuditOutcomeEnum.Success, null, ResourceTypeEnum.System, OperationTypeEnum.Admin);
            await RouteHelpers.JsonAsync(context, 202, new RestartResponse()).ConfigureAwait(false);
            _Server.Logging.Alert("[Settings] restart requested by " + RouteHelpers.Context(context).PrincipalName);
            _ = Task.Run(async () =>
            {
                await Task.Delay(250).ConfigureAwait(false);
                _Server.RequestRestart?.Invoke();
            });
        }

        private static string CameraSettings(WinkSettings settings)
        {
            return String.Join("|", settings.Recording.Enable, settings.Recording.SegmentSeconds, settings.Motion.Enable, settings.Motion.FramesPerSecond);
        }

        #endregion
    }
}

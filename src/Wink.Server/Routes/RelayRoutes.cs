namespace Wink.Server.Routes
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Enums;
    using Wink.Core.Notifications;
    using Wink.Core.Responses;
    using Wink.Server.Classes;
    using WatsonWebserver.Core;
    using RegisterServerResponse = Wink.Relay.Sdk.RegisterServerResponse;
    using RelayException = Wink.Relay.Sdk.RelayException;

    /// <summary>
    /// Routes for the Wink notification relay, which carries alerts to the Wink app.
    /// </summary>
    public class RelayRoutes
    {
        #region Public-Members

        /// <summary>
        /// Name this server gives itself at the relay.
        /// </summary>
        public const string ServerName = "Wink";

        /// <summary>
        /// Message when registering while the relay is off.
        /// </summary>
        public const string RelayOff = "The relay is off. Turn it on in Settings, Alerts (Notifications.Relay.Enable) before registering.";

        #endregion

        #region Private-Members

        private const string _Tag = "Alerts";
        private const string _BasePath = "/api/v1/notifications/relay";

        private readonly ServerContext _Server;
        private readonly SemaphoreSlim _Gate = new SemaphoreSlim(1, 1);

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
                RouteRegistrar.Meta("getRelayStatus", "Get the relay status", _Tag,
                    "Whether the relay is on and this server is registered with it, this server's identifier at the relay, when the relay last answered, the last error, and how many phones the relay knows. While the relay is on and this server is registered, the relay's record is asked for at most every 30 seconds. A relay that cannot be reached is shown in LastError, not as an error status.")
                    .WithResponse(200, RouteRegistrar.Json("Status.", typeof(RelayStatus))));
            routes.Add(HttpMethod.POST, _BasePath + "/register", RequestTypeEnum.Authenticated, RegisterAsync,
                RouteRegistrar.Meta("registerRelay", "Register with the relay", _Tag,
                    "Registers this server with the relay, stores the keys, and registers every active phone. Idempotent: a server that already has keys keeps them, registers any active phone the relay does not know, and reads the status again, with LastError set when the relay cannot be reached. The relay must be on.")
                    .WithResponse(200, RouteRegistrar.Json("Status.", typeof(RelayStatus)))
                    .WithResponse(409, RouteRegistrar.Error(RelayOff))
                    .WithResponse(429, RouteRegistrar.Error("The relay allows only a few registrations from one address each hour."))
                    .WithResponse(502, RouteRegistrar.Error("The relay could not be reached, did not answer in time, or refused.")));
            routes.Add(HttpMethod.DELETE, _BasePath + "/register", RequestTypeEnum.Authenticated, ForgetAsync,
                RouteRegistrar.Meta("forgetRelay", "Leave the relay", _Tag,
                    "Tells the relay to forget this server and its phones, then clears the keys and every phone's link to the relay. Keys the relay no longer accepts and a server it no longer knows are not errors. Idempotent.")
                    .WithResponse(200, RouteRegistrar.Json("Status.", typeof(RelayStatus)))
                    .WithResponse(429, RouteRegistrar.Error("The relay is limiting requests from this server."))
                    .WithResponse(502, RouteRegistrar.Error("The relay could not be reached, did not answer in time, or refused. The keys are kept so that you can try again.")));
        }

        #endregion

        #region Private-Methods

        private async Task StatusAsync(HttpContextBase context)
        {
            bool cached = _Server.Relay.StatusCached;
            RelayStatus status = await _Server.Relay.GetStatusAsync(false, context.Token).ConfigureAwait(false);
            if (!cached)
            {
                // Only reads that reached out to the relay are recorded; cached reads are not.
                _Server.Audit.Record(RouteHelpers.Context(context), AuditEventTypeEnum.SettingsChanged,
                    status.LastError == null ? AuditOutcomeEnum.Success : AuditOutcomeEnum.Failure,
                    status.LastError == null ? "Read the relay status." : "Read the relay status: " + status.LastError,
                    ResourceTypeEnum.Notification, OperationTypeEnum.Read, status.ServerId);
            }

            await RouteHelpers.JsonAsync(context, 200, status).ConfigureAwait(false);
        }

        private async Task RegisterAsync(HttpContextBase context)
        {
            RequestContext request = RouteHelpers.Context(context);
            await _Gate.WaitAsync(context.Token).ConfigureAwait(false);
            try
            {
                if (!_Server.Settings.Notifications.Relay.Enable)
                {
                    _Server.Audit.Record(request, AuditEventTypeEnum.SettingsChanged, AuditOutcomeEnum.Failure, "Could not register with the relay: it is off.", ResourceTypeEnum.Notification, OperationTypeEnum.Create);
                    throw ApiException.Conflict(RelayOff);
                }

                RelayStatus status;
                if (_Server.Relay.Registered)
                {
                    status = await _Server.Relay.GetStatusAsync(true, context.Token).ConfigureAwait(false);
                    if (status.LastError == null)
                    {
                        // Phones that the relay lost, or that joined while it could not be reached, join again now.
                        int rejoined = await RegisterPendingAsync(context.Token).ConfigureAwait(false);
                        if (rejoined > 0) status = await _Server.Relay.GetStatusAsync(true, context.Token).ConfigureAwait(false);
                    }

                    _Server.Audit.Record(request, AuditEventTypeEnum.SettingsChanged, AuditOutcomeEnum.Success, "Already registered with the relay; kept the keys.", ResourceTypeEnum.Notification, OperationTypeEnum.Update, status.ServerId);
                    await RouteHelpers.JsonAsync(context, 200, status).ConfigureAwait(false);
                    return;
                }

                RegisterServerResponse keys;
                try
                {
                    using (CancellationTokenSource timeout = _Server.Relay.CallTimeout(context.Token))
                    {
                        keys = await _Server.Relay.RegisterServerAsync(ServerName, ServerVersion.Value, timeout.Token).ConfigureAwait(false);
                    }
                }
                catch (Exception ex) when (ex is RelayException || (ex is OperationCanceledException && !context.Token.IsCancellationRequested))
                {
                    ApiException error = Translate(ex, "register this server");
                    _Server.Audit.Record(request, AuditEventTypeEnum.SettingsChanged, AuditOutcomeEnum.Failure, "Could not register with the relay: " + error.Message, ResourceTypeEnum.Notification, OperationTypeEnum.Create);
                    throw error;
                }

                await _Server.SettingsManager.SetRelayCredentialAsync(keys.AccessKey, keys.SecretKey, context.Token).ConfigureAwait(false);
                _Server.Logging.Info("[Alerts] registered with the relay at " + _Server.Settings.Notifications.Relay.Url + " as server " + keys.ServerId);

                int phones = await RegisterPendingAsync(context.Token).ConfigureAwait(false);
                _Server.Audit.Record(request, AuditEventTypeEnum.SettingsChanged, AuditOutcomeEnum.Success,
                    "Registered with the relay as server " + keys.ServerId + ", with " + phones + " phone" + (phones == 1 ? String.Empty : "s") + ".",
                    ResourceTypeEnum.Notification, OperationTypeEnum.Create, keys.ServerId);
                status = await _Server.Relay.GetStatusAsync(true, context.Token).ConfigureAwait(false);
                await RouteHelpers.JsonAsync(context, 200, status).ConfigureAwait(false);
            }
            finally
            {
                _Gate.Release();
            }
        }

        private async Task ForgetAsync(HttpContextBase context)
        {
            RequestContext request = RouteHelpers.Context(context);
            await _Gate.WaitAsync(context.Token).ConfigureAwait(false);
            try
            {
                int phones;
                try
                {
                    using (CancellationTokenSource timeout = _Server.Relay.CallTimeout(context.Token))
                    {
                        phones = await _Server.Relay.ForgetServerAsync(timeout.Token).ConfigureAwait(false);
                    }
                }
                catch (Exception ex) when (ex is RelayException || (ex is OperationCanceledException && !context.Token.IsCancellationRequested))
                {
                    ApiException error = Translate(ex, "forget this server");
                    _Server.Audit.Record(request, AuditEventTypeEnum.SettingsChanged, AuditOutcomeEnum.Failure, "Could not leave the relay: " + error.Message, ResourceTypeEnum.Notification, OperationTypeEnum.Delete);
                    throw error;
                }

                await _Server.SettingsManager.SetRelayCredentialAsync(null, null, context.Token).ConfigureAwait(false);
                _Server.Relay.Reset();
                _Server.Audit.Record(request, AuditEventTypeEnum.SettingsChanged, AuditOutcomeEnum.Success,
                    "Left the relay and cleared the keys and " + phones + " phone link" + (phones == 1 ? String.Empty : "s") + ".",
                    ResourceTypeEnum.Notification, OperationTypeEnum.Delete);
                RelayStatus status = await _Server.Relay.GetStatusAsync(true, context.Token).ConfigureAwait(false);
                await RouteHelpers.JsonAsync(context, 200, status).ConfigureAwait(false);
            }
            finally
            {
                _Gate.Release();
            }
        }

        private async Task<int> RegisterPendingAsync(CancellationToken token)
        {
            try
            {
                using (CancellationTokenSource timeout = _Server.Relay.CallTimeout(token))
                {
                    return await _Server.Relay.RegisterPendingDevicesAsync(timeout.Token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested)
            {
                // The rest are registered when they are first needed.
                _Server.Logging.Warn("[Alerts] the relay did not take every phone in time; the rest join when they are next needed");
                return 0;
            }
        }

        private ApiException Translate(Exception ex, string action)
        {
            string url = _Server.Settings.Notifications.Relay.Url;
            RelayException? relay = ex as RelayException;
            if (relay == null)
                return new ApiException(ApiErrorEnum.BadGateway, 502, "The relay at " + url + " did not answer within " + _Server.Relay.CallTimeoutMs + " ms.");
            if (relay.StatusCode == 0)
                return new ApiException(ApiErrorEnum.BadGateway, 502, "The relay at " + url + " could not be reached: " + (relay.InnerException?.Message ?? relay.Message));
            if (relay.StatusCode == 429)
                return new ApiException(ApiErrorEnum.TooManyRequests, 429, "The relay refused to " + action + " for now because of too many requests."
                    + (relay.RetryAfterSeconds == null ? " Try again later." : " Try again in " + relay.RetryAfterSeconds.Value + " seconds."));
            return new ApiException(ApiErrorEnum.BadGateway, 502, "The relay at " + url + " refused to " + action + ": " + RelayConnector.Describe(relay));
        }

        #endregion
    }
}

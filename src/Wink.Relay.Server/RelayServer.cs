namespace Wink.Relay.Server
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Wink.Relay.Core.Database;
    using Wink.Relay.Core.Enums;
    using Wink.Relay.Core.Helpers;
    using Wink.Relay.Core.Services;
    using Wink.Relay.Core.Settings;
    using Wink.Relay.Server.Classes;
    using Wink.Relay.Server.Routes;
    using Wink.Relay.Server.Services;
    using WatsonWebserver;
    using WatsonWebserver.Core;
    using WatsonWebserver.Core.OpenApi;

    /// <summary>
    /// The Wink notification relay: database, push sender, background work, and the REST API.
    /// </summary>
    public class RelayServer : IDisposable
    {
        #region Public-Members

        /// <summary>
        /// Services, available after the relay has started.
        /// </summary>
        /// <exception cref="InvalidOperationException">Thrown before the relay has started.</exception>
        public RelayContext Context
        {
            get
            {
                return _Context ?? throw new InvalidOperationException("The relay has not started.");
            }
        }

        /// <summary>
        /// Housekeeping, available after the relay has started. Tests run it on demand.
        /// </summary>
        /// <exception cref="InvalidOperationException">Thrown before the relay has started.</exception>
        public MaintenanceService Maintenance
        {
            get
            {
                return _Maintenance ?? throw new InvalidOperationException("The relay has not started.");
            }
        }

        /// <summary>
        /// URL for reaching the relay from this machine.
        /// </summary>
        public string BaseUrl
        {
            get
            {
                RestSettings rest = _SettingsManager.Settings.Rest;
                bool any = rest.Hostname == "*" || rest.Hostname == "0.0.0.0" || rest.Hostname == "+";
                return (rest.Ssl ? "https://" : "http://") + (any ? "127.0.0.1" : rest.Hostname) + ":" + rest.Port;
            }
        }

        /// <summary>
        /// Registered routes, as method and path.
        /// </summary>
        public List<string> Routes
        {
            get
            {
                return _Routes?.Registered ?? new List<string>();
            }
        }

        /// <summary>
        /// Raised when the publisher asks for a restart.
        /// </summary>
        public event EventHandler? RestartRequested;

        #endregion

        #region Private-Members

        private const string _Header = "[RelayServer] ";

        private readonly RelaySettingsManager _SettingsManager;
        private readonly LoggingModule _Logging;
        private readonly IPushSender? _InjectedSender;
        private readonly ClientAddressResolver _ClientAddresses;
        private ExpoPushSender? _OwnedSender = null;
        private DatabaseDriverBase? _Database = null;
        private RelayContext? _Context = null;
        private RequestHistoryCaptureService? _Capture = null;
        private MaintenanceService? _Maintenance = null;
        private Webserver? _Server = null;
        private RouteRegistrar? _Routes = null;
        private bool _Disposed = false;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="settingsManager">Settings.</param>
        /// <param name="logging">Log.</param>
        /// <param name="sender">Push sender, or null for Expo with the configured settings.</param>
        /// <exception cref="ArgumentNullException">Thrown when settingsManager or logging is null.</exception>
        public RelayServer(RelaySettingsManager settingsManager, LoggingModule logging, IPushSender? sender = null)
        {
            _SettingsManager = settingsManager ?? throw new ArgumentNullException(nameof(settingsManager));
            _Logging = logging ?? throw new ArgumentNullException(nameof(logging));
            _InjectedSender = sender;
            RestSettings rest = settingsManager.Settings.Rest;
            _ClientAddresses = new ClientAddressResolver(rest.TrustForwardedHeaders, rest.TrustedProxies);
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Start.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task StartAsync(CancellationToken token = default)
        {
            RelaySettings settings = _SettingsManager.Settings;
            if (String.IsNullOrWhiteSpace(settings.Expo.AccessToken))
                _Logging.Warn(_Header + "Expo.AccessToken is not set. Expo accepts pushes without it only when the project does not require access tokens.");
            if (String.IsNullOrWhiteSpace(settings.Security.AdminKey))
                _Logging.Warn(_Header + "Security.AdminKey is not set. The admin routes refuse every request.");

            _Database = await DatabaseDriverFactory.CreateAndInitializeAsync(settings.Database, token).ConfigureAwait(false);
            _Logging.Info(_Header + "database ready, schema version " + _Database.SchemaVersion);

            IPushSender sender = _InjectedSender ?? (_OwnedSender = new ExpoPushSender(() => _SettingsManager.Settings, _Logging));
            _Context = new RelayContext(_SettingsManager, _Logging, _Database, sender);
            _Context.RequestRestart = () => RestartRequested?.Invoke(this, EventArgs.Empty);
            _Context.Audit.Start();
            int seeded = await _Context.Notifications.SeedLimitsAsync(token).ConfigureAwait(false);
            if (seeded > 0) _Logging.Info(_Header + "counted " + seeded + " push(es) from the last hour toward the limits");

            _Capture = new RequestHistoryCaptureService(_Database, () => _SettingsManager.Settings, _Logging);
            _Capture.Start();
            _Maintenance = new MaintenanceService(_Database, _Context.Authentication, _Context.Servers, _Context.Notifications, () => _SettingsManager.Settings, _Logging);
            await _Maintenance.RefreshGaugesAsync(token).ConfigureAwait(false);
            _Maintenance.Start();
            _Context.Receipts.Start();

            _Server = BuildWebserver(settings);
            _Routes = new RouteRegistrar(_Server, _Context);
            new SystemRoutes(_Context).Register(_Routes);
            new ServerRoutes(_Context).Register(_Routes);
            new DeviceRoutes(_Context).Register(_Routes);
            new NotificationRoutes(_Context).Register(_Routes);
            new AdminServerRoutes(_Context).Register(_Routes);
            new PushRoutes(_Context).Register(_Routes);
            new AuditRoutes(_Context).Register(_Routes);
            new SettingsRoutes(_Context).Register(_Routes);
            new RequestHistoryRoutes(_Context).Register(_Routes);

            _Server.Start(token);
            _Logging.Info(_Header + "listening on " + BaseUrl);
        }

        /// <summary>
        /// Stop.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task StopAsync(CancellationToken token = default)
        {
            try
            {
                _Server?.Stop();
            }
            catch (Exception ex)
            {
                _Logging.Debug(_Header + "stop: " + ex.Message);
            }

            if (_Maintenance != null) await _Maintenance.StopAsync().ConfigureAwait(false);
            if (_Context != null)
            {
                await _Context.Receipts.StopAsync().ConfigureAwait(false);
                await _Context.Audit.StopAsync().ConfigureAwait(false);
            }

            if (_Capture != null) await _Capture.StopAsync(token).ConfigureAwait(false);
            if (_Database != null) await _Database.CloseAsync(token).ConfigureAwait(false);
            _Logging.Info(_Header + "stopped");
        }

        /// <summary>
        /// Write out queued request history. For tests.
        /// </summary>
        /// <param name="timeoutMs">Milliseconds to wait.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>True when the queue is empty.</returns>
        public Task<bool> FlushRequestHistoryAsync(int timeoutMs, CancellationToken token = default)
        {
            return _Capture == null ? Task.FromResult(true) : _Capture.FlushAsync(timeoutMs, token);
        }

        /// <summary>
        /// Release resources.
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        #endregion

        #region Protected-Methods

        /// <summary>
        /// Release resources.
        /// </summary>
        /// <param name="disposing">True when called from Dispose.</param>
        protected virtual void Dispose(bool disposing)
        {
            if (_Disposed) return;
            if (disposing)
            {
                _Server?.Dispose();
                _Maintenance?.Dispose();
                _Context?.Receipts.Dispose();
                _Capture?.Dispose();
                _OwnedSender?.Dispose();
                _Database?.Dispose();
            }

            _Disposed = true;
        }

        #endregion

        #region Private-Methods

        private Webserver BuildWebserver(RelaySettings settings)
        {
            WebserverSettings ws = new WebserverSettings(settings.Rest.Hostname, settings.Rest.Port, settings.Rest.Ssl);
            ws.IO.MaxRequestBodySize = settings.Rest.MaxRequestBodyBytes;
            ws.Headers.DefaultHeaders = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            // Watson measures every request. Radiant serves the numbers, so Watson's own metrics endpoint stays off.
            ws.Telemetry.Enable = settings.Telemetry.Enable;
            ws.Telemetry.EnableMetrics = true;
            ws.Telemetry.EnableTraces = true;
            ws.Telemetry.PropagateContext = true;
            ws.Telemetry.Prometheus.Enable = false;

            Webserver server = new Webserver(ws, DefaultRouteAsync);
            server.Events.Logger = message => _Logging.Debug("[Watson] " + message);
            server.Routes.PreRouting = PreRoutingAsync;
            server.Routes.Preflight = PreflightAsync;
            server.Routes.AuthenticateRequest = AuthenticateAsync;
            server.Routes.PostRouting = PostRoutingAsync;
            server.Routes.Exception = ExceptionAsync;

            server.UseOpenApi(openApi =>
            {
                openApi.Info.Title = "Wink notification relay API";
                openApi.Info.Version = ServerVersion.Value;
                openApi.Info.Description = "Delivers Wink alerts to phones through Expo's push service. A Wink server registers with POST /v1.0/servers, then signs every request with x-access-key, x-date, x-nonce, and x-signature. The publisher's routes take x-api-key.";
                openApi.DocumentPath = "/openapi.json";
                openApi.SwaggerUiPath = "/swagger";
                openApi.EnableOpenApi = true;
                openApi.EnableSwaggerUi = true;
                AddTag(openApi, "System", "Health.");
                AddTag(openApi, "Servers", "Registration and the calling server.");
                AddTag(openApi, "Devices", "The calling server's phones.");
                AddTag(openApi, "Notifications", "Sending alerts.");
                AddTag(openApi, "Admin", "The publisher's view of servers, pushes, and the audit trail.");
                AddTag(openApi, "Settings", "Relay settings and restart.");
                AddTag(openApi, "Request History", "Captured requests.");
            });

            return server;
        }

        private static void AddTag(OpenApiSettings openApi, string name, string description)
        {
            openApi.Tags.Add(new OpenApiTag { Name = name, Description = description });
        }

        private async Task PreRoutingAsync(HttpContextBase context)
        {
            string? requestId = context.Request.Headers["x-request-id"];
            if (String.IsNullOrWhiteSpace(requestId) || requestId.Length > 64) requestId = IdGenerator.Generate("rqi_");

            string path = context.Request.Url.RawWithoutQuery ?? String.Empty;
            string? sourceIp = await _ClientAddresses.ResolveAsync(context.Request.Source.IpAddress, context.Request.Headers["X-Forwarded-For"], context.Token).ConfigureAwait(false);
            context.Metadata = new RequestContext
            {
                RequestId = requestId, SourceIp = sourceIp, Method = context.Request.Method.ToString(), Path = path
            };
            context.Response.Headers["x-request-id"] = requestId;
        }

        private async Task PreflightAsync(HttpContextBase context)
        {
            // Browsers have no business calling the relay, so preflight requests get no CORS grant.
            context.Response.StatusCode = 204;
            await context.Response.Send(context.Token).ConfigureAwait(false);
        }

        private async Task AuthenticateAsync(HttpContextBase context)
        {
            try
            {
                string rawWithQuery = context.Request.Url.RawWithQuery ?? String.Empty;
                int question = rawWithQuery.IndexOf('?');
                string? query = question >= 0 ? rawWithQuery.Substring(question + 1) : null;
                string path = context.Request.Url.RawWithoutQuery ?? "/";
                byte[]? body = context.Request.ContentLength > 0 || context.Request.ChunkedTransfer ? context.Request.DataAsBytes : null;
                await _Context!.Authentication.AuthenticateAsync(RouteHelpers.Context(context), context.Request.Headers, context.Request.Method.ToString(), path, query, body, context.Token).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                await RouteHelpers.ExceptionAsync(context, ex).ConfigureAwait(false);
            }
        }

        private Task PostRoutingAsync(HttpContextBase context)
        {
            context.Timestamp.End = DateTime.UtcNow;
            if (context.Request.Method != HttpMethod.OPTIONS) _Capture?.Capture(context);
            return Task.CompletedTask;
        }

        private async Task ExceptionAsync(HttpContextBase context, Exception ex)
        {
            _Logging.Warn(_Header + context.Request.Method + " request " + RouteHelpers.Context(context).RequestId + " failed: " + ex.GetType().Name + ": " + ex.Message);
            await RouteHelpers.ExceptionAsync(context, ex).ConfigureAwait(false);
        }

        private static async Task DefaultRouteAsync(HttpContextBase context)
        {
            await RouteHelpers.ErrorAsync(context, ApiErrorEnum.NotFound, 404, "No route matches " + context.Request.Method + " " + context.Request.Url.RawWithoutQuery + ".").ConfigureAwait(false);
        }

        #endregion
    }
}

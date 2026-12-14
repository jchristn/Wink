namespace Wink.Server
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Wink.Core.Cameras;
    using Wink.Core.Database;
    using Wink.Core.Enums;
    using Wink.Core.Helpers;
    using Wink.Core.Settings;
    using Wink.Server.Classes;
    using Wink.Server.Routes;
    using Wink.Server.Services;
    using WatsonWebserver;
    using WatsonWebserver.Core;
    using WatsonWebserver.Core.OpenApi;

    /// <summary>
    /// The Wink server: database, cameras, background work, and the REST API.
    /// </summary>
    public class WinkServer : IDisposable
    {
        #region Public-Members

        /// <summary>
        /// Services, available after the server has started.
        /// </summary>
        /// <exception cref="InvalidOperationException">Thrown before the server has started.</exception>
        public ServerContext Context
        {
            get
            {
                return _Context ?? throw new InvalidOperationException("The server has not started.");
            }
        }

        /// <summary>
        /// URL for reaching the server from this machine.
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
        /// Raised when an administrator asks for a restart.
        /// </summary>
        public event EventHandler? RestartRequested;

        #endregion

        #region Private-Members

        private const string _Header = "[WinkServer] ";

        private readonly SettingsManager _SettingsManager;
        private readonly LoggingModule _Logging;
        private readonly IImageDescriber? _Describer;
        private readonly DiscoveryOptions? _DiscoveryOptions;
        private readonly Func<string, string?> _Environment;
        private readonly ClientAddressResolver _ClientAddresses;
        private DatabaseDriverBase? _Database = null;
        private ServerContext? _Context = null;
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
        /// <param name="describer">Describes pictures, or null for PolyPrompt.</param>
        /// <param name="environment">Reads an environment variable, or null for the process environment.</param>
        /// <param name="discovery">Ports and limits for camera discovery. Tests change them.</param>
        public WinkServer(SettingsManager settingsManager, LoggingModule logging, IImageDescriber? describer = null, Func<string, string?>? environment = null, DiscoveryOptions? discovery = null)
        {
            _SettingsManager = settingsManager ?? throw new ArgumentNullException(nameof(settingsManager));
            _Logging = logging ?? throw new ArgumentNullException(nameof(logging));
            _Describer = describer;
            _DiscoveryOptions = discovery;
            _Environment = environment ?? Environment.GetEnvironmentVariable;
            _ClientAddresses = new ClientAddressResolver(_Environment(ClientAddressResolver.TrustedProxiesVariable));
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
            WinkSettings settings = _SettingsManager.Settings;
            _Database = await DatabaseDriverFactory.CreateAndInitializeAsync(settings.Database, token).ConfigureAwait(false);
            _Logging.Info(_Header + settings.Database.Type + " database ready, schema version " + _Database.SchemaVersion);

            await new IdentitySeeder(_Database, _Logging, _Environment).SeedAsync(token).ConfigureAwait(false);

            _Context = new ServerContext(_SettingsManager, _Logging, _Database, _Describer, _DiscoveryOptions);
            _Context.RequestRestart = () => RestartRequested?.Invoke(this, EventArgs.Empty);
            _Context.Audit.Start();
            _Context.FfmpegVersion = await _Context.Cameras.Inspector.FfmpegVersionAsync(token).ConfigureAwait(false);
            if (_Context.FfmpegVersion == null) _Logging.Alert(_Header + "ffmpeg was not found at '" + settings.Media.FfmpegPath + "'. Cameras cannot work without it.");

            _Capture = new RequestHistoryCaptureService(_Database, () => _SettingsManager.Settings, _Logging);
            _Capture.Start();
            _Maintenance = new MaintenanceService(_Database, _Context.Retention, _Context.Authentication, _Context.Tickets, () => _SettingsManager.Settings, _Logging);
            _Maintenance.Start();
            await _Context.Cameras.StartAsync(token).ConfigureAwait(false);
            _Context.Notifications.Start();
            await _Context.Clips.StartAsync(token).ConfigureAwait(false);
            _Context.Discovery.Start();
            _Context.Devices.Start();

            _Server = BuildWebserver(settings);
            _Routes = new RouteRegistrar(_Server, _Context);
            new SystemRoutes(_Context).Register(_Routes);
            new TokenRoutes(_Context).Register(_Routes);
            new UserRoutes(_Context).Register(_Routes);
            new CredentialRoutes(_Context).Register(_Routes);
            new SessionRoutes(_Context).Register(_Routes);
            new AuditRoutes(_Context).Register(_Routes);
            new CameraRoutes(_Context).Register(_Routes);
            new DiscoveryRoutes(_Context).Register(_Routes);
            new RecordingRoutes(_Context).Register(_Routes);
            new ClipRoutes(_Context).Register(_Routes);
            new AiRoutes(_Context).Register(_Routes);
            new EventRoutes(_Context).Register(_Routes);
            new MediaRoutes(_Context).Register(_Routes);
            new ShareRoutes(_Context).Register(_Routes);
            new SettingsRoutes(_Context).Register(_Routes);
            new RequestHistoryRoutes(_Context).Register(_Routes);
            new NotificationDeviceRoutes(_Context).Register(_Routes);
            new NotificationChannelRoutes(_Context).Register(_Routes);
            new NotificationDeliveryRoutes(_Context).Register(_Routes);
            new RelayRoutes(_Context).Register(_Routes);

            _Server.Start(token);
            _Logging.Info(_Header + "listening on " + BaseUrl);
        }

        /// <summary>
        /// Stop, finishing recordings in progress.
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
                await _Context.Devices.StopAsync().ConfigureAwait(false);
                await _Context.Discovery.StopAsync().ConfigureAwait(false);
                await _Context.Clips.StopAsync().ConfigureAwait(false);
                await _Context.Notifications.StopAsync(token).ConfigureAwait(false);
                await _Context.Cameras.StopAsync().ConfigureAwait(false);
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
                _Context?.Devices.Dispose();
                _Context?.Discovery.Dispose();
                _Context?.Clips.Dispose();
                _Context?.Notifications.Dispose();
                _Context?.Relay.Dispose();
                _Context?.Cameras.Dispose();
                _Capture?.Dispose();
                _Database?.Dispose();
            }

            _Disposed = true;
        }

        #endregion

        #region Private-Methods

        private Webserver BuildWebserver(WinkSettings settings)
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
                openApi.Info.Title = "Wink API";
                openApi.Info.Version = ServerVersion.Value;
                openApi.Info.Description = "Wink is a home security base station for network cameras. Get a token from POST /v1.0/token, then send it as 'Authorization: Bearer <token>'.";
                openApi.DocumentPath = "/openapi.json";
                openApi.SwaggerUiPath = "/swagger";
                openApi.EnableOpenApi = true;
                openApi.EnableSwaggerUi = true;
                AddTag(openApi, "System", "Health, server information, and overview numbers.");
                AddTag(openApi, "Sign-in", "Session tokens.");
                AddTag(openApi, "Cameras", "Cameras, discovery, live view, and snapshots.");
                AddTag(openApi, "Recordings", "Recorded video.");
                AddTag(openApi, "Events", "Motion and connection events.");
                AddTag(openApi, "Media", "Temporary links to video and pictures.");
                AddTag(openApi, "Clips", "Parts of recordings that were saved.");
                AddTag(openApi, "Shared clips", "Public links to clips. They need no sign-in.");
                AddTag(openApi, "Identity", "Users, API keys, and sessions.");
                AddTag(openApi, "AI", "AI endpoints and harnesses for later use.");
                AddTag(openApi, "Audit", "Security events.");
                AddTag(openApi, "Settings", "Server settings and restart.");
                AddTag(openApi, "Request History", "Captured requests.");
                AddTag(openApi, "Alerts", "Phones, ntfy and webhook channels, alert deliveries, and the relay.");
            });

            return server;
        }

        private static void AddTag(OpenApiSettings openApi, string name, string description)
        {
            openApi.Tags.Add(new OpenApiTag { Name = name, Description = description });
        }

        private static bool IsDocumentation(string path)
        {
            return path.Equals("/openapi.json", StringComparison.OrdinalIgnoreCase) || path.StartsWith("/swagger", StringComparison.OrdinalIgnoreCase);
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

            // Watson adds its own CORS headers to the documentation pages, and browsers reject duplicates.
            if (!IsDocumentation(path)) AddCors(context);
        }

        private async Task PreflightAsync(HttpContextBase context)
        {
            context.Response.StatusCode = 204;
            AddCors(context);
            context.Response.Headers["Access-Control-Max-Age"] = "86400";
            await context.Response.Send(context.Token).ConfigureAwait(false);
        }

        private async Task AuthenticateAsync(HttpContextBase context)
        {
            try
            {
                string? error = await _Context!.Authentication.AuthenticateAsync(RouteHelpers.Context(context), context.Request.Headers, context.Token).ConfigureAwait(false);
                if (error == null)
                {
                    // The address people use for Wink tells which network the cameras are probably on.
                    _Context.Discovery.LearnFrom(context.Request.Headers["X-Forwarded-Host"], context.Request.Headers["Host"], context.Request.Headers["X-Forwarded-For"], context.Request.Source.IpAddress);
                    return;
                }
                context.Response.Headers["WWW-Authenticate"] = "Bearer";
                await RouteHelpers.ErrorAsync(context, ApiErrorEnum.AuthenticationFailed, 401, error).ConfigureAwait(false);
            }
            catch (ApiException ex)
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
            _Logging.Warn(_Header + context.Request.Method + " request " + RouteHelpers.Context(context).RequestId + " failed: " + ex);
            await RouteHelpers.ExceptionAsync(context, ex).ConfigureAwait(false);
        }

        private static async Task DefaultRouteAsync(HttpContextBase context)
        {
            await RouteHelpers.ErrorAsync(context, ApiErrorEnum.NotFound, 404, "No route matches " + context.Request.Method + " " + context.Request.Url.RawWithoutQuery + ".").ConfigureAwait(false);
        }

        private static void AddCors(HttpContextBase context)
        {
            // Any origin is safe here because the API never uses cookies: a page must already hold a token to do anything.
            context.Response.Headers["Access-Control-Allow-Origin"] = "*";
            context.Response.Headers["Access-Control-Allow-Methods"] = "GET, POST, PUT, DELETE, OPTIONS, HEAD";
            context.Response.Headers["Access-Control-Allow-Headers"] = "Content-Type, Authorization, Range, x-token, x-email, x-password, x-access-key, x-secret-key, x-request-id, traceparent, tracestate";
            context.Response.Headers["Access-Control-Expose-Headers"] = "x-request-id, Location, Retry-After, Content-Disposition, Content-Range, Accept-Ranges";
        }

        #endregion
    }
}

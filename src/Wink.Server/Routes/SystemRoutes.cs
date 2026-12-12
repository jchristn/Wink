namespace Wink.Server.Routes
{
    using System;
    using System.Collections.Generic;
    using System.Runtime.InteropServices;
    using System.Threading.Tasks;
    using Wink.Core.Enums;
    using Wink.Core.Requests;
    using Wink.Core.Responses;
    using Wink.Core.Settings;
    using Wink.Server.Classes;
    using WatsonWebserver.Core;
    using WatsonWebserver.Core.OpenApi;
    using AuthorizationResultEnum = Wink.Core.Enums.AuthorizationResultEnum;

    /// <summary>
    /// Health, server information, and overview routes.
    /// </summary>
    public class SystemRoutes
    {
        #region Private-Members

        private readonly ServerContext _Server;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="server">Server context.</param>
        public SystemRoutes(ServerContext server)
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
            routes.Add(HttpMethod.HEAD, "/", RequestTypeEnum.Anonymous, HeadAsync,
                RouteRegistrar.Meta("headRoot", "Check that the server answers", "System", "Returns 200 without a body.").WithResponse(200, OpenApiResponseMetadata.Create("The server answers.")));
            routes.Add(HttpMethod.GET, "/", RequestTypeEnum.Anonymous, RootAsync,
                RouteRegistrar.Meta("getRoot", "Server page", "System", "A small page with links to the API documentation.").WithResponse(200, OpenApiResponseMetadata.Text("HTML.")));
            routes.Add(HttpMethod.GET, "/v1.0/api/health", RequestTypeEnum.Anonymous, HealthAsync,
                RouteRegistrar.Meta("getHealth", "Server health", "System", "For container health checks. Needs no sign-in.").WithResponse(200, RouteRegistrar.Json("Health.", typeof(HealthResponse))));
            routes.Add(HttpMethod.GET, "/v1.0/api/server-info", RequestTypeEnum.Authenticated, InfoAsync,
                RouteRegistrar.Meta("getServerInfo", "Server information", "System", "Versions and which features are on.").WithResponse(200, RouteRegistrar.Json("Information.", typeof(ServerInfoResponse))));
            routes.Add(HttpMethod.GET, "/api/v1/overview", RequestTypeEnum.Authenticated, OverviewAsync,
                RouteRegistrar.Meta("getOverview", "Overview numbers", "System", "Numbers for the home page, limited to the cameras you may see.").WithResponse(200, RouteRegistrar.Json("Numbers.", typeof(OverviewResponse))));
        }

        #endregion

        #region Private-Methods

        private static async Task HeadAsync(HttpContextBase context)
        {
            context.Response.StatusCode = 200;
            await context.Response.Send(context.Token).ConfigureAwait(false);
        }

        private static async Task RootAsync(HttpContextBase context)
        {
            context.Response.StatusCode = 200;
            context.Response.ContentType = "text/html; charset=utf-8";
            await context.Response.Send(
                "<!DOCTYPE html><html lang=\"en\"><head><meta charset=\"utf-8\"><title>Wink</title></head><body style=\"font-family:system-ui;margin:3rem\"><h1>Wink</h1><p>The Wink server is running, version "
                + ServerVersion.Value + ".</p><p><a href=\"/swagger\">API documentation</a></p></body></html>", context.Token).ConfigureAwait(false);
        }

        private async Task HealthAsync(HttpContextBase context)
        {
            bool ffmpeg = _Server.FfmpegVersion != null;
            await RouteHelpers.JsonAsync(context, 200, new HealthResponse
            {
                Status = ffmpeg ? "Healthy" : "Degraded", Version = ServerVersion.Value, StartedUtc = _Server.StartedUtc, UptimeSeconds = Uptime(), FfmpegAvailable = ffmpeg
            }).ConfigureAwait(false);
        }

        private async Task InfoAsync(HttpContextBase context)
        {
            WinkSettings settings = _Server.Settings;
            await RouteHelpers.JsonAsync(context, 200, new ServerInfoResponse
            {
                Version = ServerVersion.Value,
                StartedUtc = _Server.StartedUtc,
                UptimeSeconds = Uptime(),
                Runtime = RuntimeInformation.FrameworkDescription,
                OperatingSystem = RuntimeInformation.OSDescription,
                FfmpegVersion = _Server.FfmpegVersion,
                DatabaseType = _Server.Database.Type.ToString(),
                SchemaVersion = _Server.Database.SchemaVersion,
                RecordingEnabled = settings.Recording.Enable,
                MotionEnabled = settings.Motion.Enable,
                AnalysisEnabled = settings.Analysis.Enable,
                DiscoveryEnabled = settings.Discovery.Enable,
                LiveStreams = _Server.Cameras.Live.Count
            }).ConfigureAwait(false);
        }

        private async Task OverviewAsync(HttpContextBase context)
        {
            RequestContext ctx = RouteHelpers.Context(context);
            string tenant = ctx.TenantId;
            List<string>? cameras = ctx.AllowedCameraIds;
            OverviewResponse overview = new OverviewResponse
            {
                CamerasTotal = await _Server.Database.Cameras.CountAsync(new CameraQuery { AllowedCameraIds = cameras }, context.Token).ConfigureAwait(false),
                CamerasOnline = await _Server.Database.Cameras.CountAsync(new CameraQuery { AllowedCameraIds = cameras, Status = CameraStatusEnum.Online }, context.Token).ConfigureAwait(false),
                CamerasOffline = await _Server.Database.Cameras.CountAsync(new CameraQuery { AllowedCameraIds = cameras, Status = CameraStatusEnum.Offline }, context.Token).ConfigureAwait(false)
            };

            // Recordings and events have their own permissions, so a caller may see cameras without them.
            if (await _Server.Authorization.AuthorizeAsync(ctx, RequestTypeMap.For(RequestTypeEnum.Authenticated)!, context.Token).ConfigureAwait(false) == AuthorizationResultEnum.Permitted)
            {
                overview.EventsLast24Hours = await _Server.Database.Events.CountAsync(new CameraEventQuery { AllowedCameraIds = ctx.AllowedCameraIds, EventType = CameraEventTypeEnum.Motion, FromUtc = DateTime.UtcNow.AddDays(-1) }, context.Token).ConfigureAwait(false);
                overview.EventsUnacknowledged = await _Server.Database.Events.CountAsync(new CameraEventQuery { AllowedCameraIds = ctx.AllowedCameraIds, Acknowledged = false }, context.Token).ConfigureAwait(false);
            }

            if (await _Server.Authorization.AuthorizeAsync(ctx, RequestTypeMap.For(RequestTypeEnum.Authenticated)!, context.Token).ConfigureAwait(false) == AuthorizationResultEnum.Permitted)
            {
                overview.RecordingsTotal = await _Server.Database.Recordings.CountAsync(new RecordingQuery { AllowedCameraIds = ctx.AllowedCameraIds }, context.Token).ConfigureAwait(false);
                if (ctx.AllowedCameraIds == null)
                {
                    overview.RecordingBytes = await _Server.Database.Recordings.TotalBytesAsync(context.Token).ConfigureAwait(false);
                    overview.FreeBytes = _Server.Cameras.Storage.FreeBytes();
                }
            }

            await RouteHelpers.JsonAsync(context, 200, overview).ConfigureAwait(false);
        }

        private long Uptime()
        {
            return (long)(DateTime.UtcNow - _Server.StartedUtc).TotalSeconds;
        }

        #endregion
    }
}

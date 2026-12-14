namespace Wink.Server.Routes
{
    using System;
    using System.Runtime.InteropServices;
    using System.Threading.Tasks;
    using Wink.Core.Cameras;
    using Wink.Core.Database;
    using Wink.Core.Enums;
    using Wink.Core.Requests;
    using Wink.Core.Responses;
    using Wink.Core.Settings;
    using Wink.Server.Classes;
    using WatsonWebserver.Core;
    using WatsonWebserver.Core.OpenApi;

    /// <summary>
    /// Health, server information, and overview routes.
    /// </summary>
    public class SystemRoutes
    {
        #region Private-Members

        private const long _Gigabyte = 1024L * 1024L * 1024L;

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
                RouteRegistrar.Meta("getOverview", "Overview numbers", "System", "Numbers for the home page.").WithResponse(200, RouteRegistrar.Json("Numbers.", typeof(OverviewResponse))));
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
                RecordingRetentionHours = settings.Recording.RetentionHours,
                ClipRetentionDays = settings.Clips.RetentionDays,
                StorageDirectory = settings.Media.StorageDirectory,
                SettingsFile = _Server.SettingsManager.SettingsFile,
                LiveStreams = _Server.Cameras.Live.Count
            }).ConfigureAwait(false);
        }

        private async Task OverviewAsync(HttpContextBase context)
        {
            DatabaseDriverBase database = _Server.Database;
            OverviewResponse overview = new OverviewResponse
            {
                CamerasTotal = await database.Cameras.CountAsync(new CameraQuery(), context.Token).ConfigureAwait(false),
                CamerasOnline = await database.Cameras.CountAsync(new CameraQuery { Active = true, Status = CameraStatusEnum.Online }, context.Token).ConfigureAwait(false),
                CamerasOffline = await database.Cameras.CountAsync(new CameraQuery { Active = true, Status = CameraStatusEnum.Offline }, context.Token).ConfigureAwait(false),
                CamerasNew = await database.Cameras.CountAsync(new CameraQuery { IsNew = true }, context.Token).ConfigureAwait(false),
                ClipsTotal = await database.Clips.CountAsync(new ClipQuery(), context.Token).ConfigureAwait(false),
                ClipBytes = await database.Clips.TotalBytesAsync(context.Token).ConfigureAwait(false),
                EventsLast24Hours = await database.Events.CountAsync(new CameraEventQuery { EventType = CameraEventTypeEnum.Motion, FromUtc = DateTime.UtcNow.AddDays(-1) }, context.Token).ConfigureAwait(false),
                EventsUnacknowledged = await database.Events.CountAsync(new CameraEventQuery { Acknowledged = false }, context.Token).ConfigureAwait(false),
                RecordingsTotal = await database.Recordings.CountAsync(new RecordingQuery(), context.Token).ConfigureAwait(false),
                RecordingBytes = await database.Recordings.TotalBytesAsync(context.Token).ConfigureAwait(false),
                FreeBytes = _Server.Cameras.Storage.FreeBytes()
            };

            WinkSettings settings = _Server.Settings;
            RecordingSettings recording = settings.Recording;
            StorageEstimate estimate = await StorageEstimate.MeasureAsync(database, settings, DateTime.UtcNow, context.Token).ConfigureAwait(false);
            overview.RecordingBytesPerHour = estimate.BytesPerHour;
            overview.RecordingRetentionHours = recording.RetentionHours;
            if (overview.RecordingBytesPerHour != null) overview.RecordingBytesNeeded = estimate.BytesFor(recording.RetentionHours);
            if (overview.FreeBytes != null)
            {
                long available = (overview.RecordingBytes ?? 0) + overview.FreeBytes.Value - (recording.MinimumFreeGigabytes * _Gigabyte);
                if (recording.MaxStorageGigabytes > 0) available = Math.Min(available, recording.MaxStorageGigabytes * _Gigabyte);
                overview.RecordingBytesAvailable = Math.Max(0, available);
                double? hours = estimate.HoursFor(overview.RecordingBytesAvailable.Value, recording.RetentionHours);
                overview.RecordingHoursAvailable = hours == null ? null : Math.Round(hours.Value, 1);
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

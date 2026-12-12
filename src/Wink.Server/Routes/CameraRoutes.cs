namespace Wink.Server.Routes
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading.Tasks;
    using Wink.Core.Cameras;
    using Wink.Core.Database.Interfaces;
    using Wink.Core.Enums;
    using Wink.Core.Models;
    using Wink.Core.Requests;
    using Wink.Core.Responses;
    using Wink.Server.Classes;
    using WatsonWebserver.Core;
    using WatsonWebserver.Core.OpenApi;

    /// <summary>
    /// Camera routes.
    /// </summary>
    public class CameraRoutes : ResourceRoutes<Camera, CameraQuery>
    {
        #region Protected-Members

        /// <inheritdoc />
        protected override IEntityMethods<Camera, CameraQuery> Store
        {
            get
            {
                return Server.Database.Cameras;
            }
        }

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="server">Server context.</param>
        public CameraRoutes(ServerContext server) : base(server, "cameras", "Camera", "Cameras")
        {
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override void Register(RouteRegistrar routes)
        {
            // Registered first: fixed paths must win over /cameras/{id}.
            routes.Add(HttpMethod.POST, BasePath + "/discover", RequestTypeEnum.Authenticated, DiscoverAsync,
                RouteRegistrar.Meta("discoverCameras", "Find cameras", Tag, "Searches the networks the server is on with ONVIF discovery. Returns at most 256 cameras.")
                    .WithResponse(200, RouteRegistrar.Json("Cameras found.", typeof(EnumerationResult<DiscoveredCamera>))));
            routes.Add(HttpMethod.POST, BasePath + "/probe", RequestTypeEnum.Authenticated, ProbeAsync,
                Describe("probeCamera", "Read a camera over ONVIF", "Returns the manufacturer, model, and stream URLs.", typeof(OnvifProbeRequest), 200, typeof(OnvifProbeResult)));
            routes.Add(HttpMethod.POST, BasePath + "/test", RequestTypeEnum.Authenticated, TestAsync,
                Describe("testStream", "Open a stream", "Returns the codec and picture size, or why the stream could not be opened.", typeof(StreamTestRequest), 200, typeof(StreamTestResult)));
            RegisterRead(routes, RequestTypeEnum.Authenticated);
            routes.Add(HttpMethod.POST, BasePath, RequestTypeEnum.Authenticated, CreateAsync, Describe("createCamera", "Create a camera", "Recording starts at once when the camera is active.", typeof(Camera), 201, typeof(Camera)));
            routes.Add(HttpMethod.PUT, BasePath + "/{id}", RequestTypeEnum.Authenticated, UpdateAsync, Describe("updateCamera", "Change a camera", "Replaces the editable fields and restarts the camera. Leave Password null to keep it.", typeof(Camera), 200, typeof(Camera)));
            routes.Add(HttpMethod.DELETE, BasePath + "/{id}", RequestTypeEnum.Authenticated, DeleteAsync, DescribeDelete("Deletes the camera with its recordings, events, and snapshots."));
            routes.Add(HttpMethod.GET, BasePath + "/{id}/snapshot", RequestTypeEnum.Authenticated, SnapshotAsync,
                RouteRegistrar.Meta("getCameraSnapshot", "Take a picture", Tag, "Returns a JPEG taken now.").WithResponse(200, OpenApiResponseMetadata.Binary("Picture.", "image/jpeg")).WithResponse(502, RouteRegistrar.Error("The camera did not answer.")));
            routes.Add(HttpMethod.POST, BasePath + "/{id}/live", RequestTypeEnum.Authenticated, LiveAsync,
                RouteRegistrar.Meta("startLiveView", "Watch live", Tag, "Starts the stream if needed and returns a temporary HLS link. Set quality to high for the full-quality stream. The stream stops when nobody watches.")
                    .WithParameter(OpenApiParameterMetadata.Query("quality", "low (default) or high.", false, OpenApiSchemaMetadata.String()))
                    .WithResponse(200, RouteRegistrar.Json("Link.", typeof(MediaLink))).WithResponse(502, RouteRegistrar.Error("The camera did not answer.")));
        }

        #endregion

        #region Protected-Methods

        /// <inheritdoc />
        protected override void Restrict(RequestContext context, CameraQuery query)
        {
            query.AllowedCameraIds = context.AllowedCameraIds;
        }

        /// <inheritdoc />
        protected override bool IsVisible(RequestContext context, Camera record)
        {
            return context.AllowsCamera(record.Id);
        }

        #endregion

        #region Private-Methods

        private async Task CreateAsync(HttpContextBase context)
        {
            RequestContext ctx = RouteHelpers.Context(context);
            Camera body = RouteHelpers.Body<Camera>(context);
            Camera camera = new Camera { TenantId = ctx.TenantId };
            Apply(body, camera);
            await Store.CreateAsync(camera, context.Token).ConfigureAwait(false);
            await Server.Cameras.ApplyAsync(camera, context.Token).ConfigureAwait(false);
            Server.Logging.Info("[Cameras] " + ctx.PrincipalName + " added " + camera.Name);
            await RouteHelpers.JsonAsync(context, 201, camera).ConfigureAwait(false);
        }

        private async Task UpdateAsync(HttpContextBase context)
        {
            Camera camera = await FindAsync(context).ConfigureAwait(false);
            Apply(RouteHelpers.Body<Camera>(context), camera);
            await Store.UpdateAsync(camera, context.Token).ConfigureAwait(false);
            await Server.Cameras.ApplyAsync(camera, context.Token).ConfigureAwait(false);
            await RouteHelpers.JsonAsync(context, 200, await FindAsync(context).ConfigureAwait(false)).ConfigureAwait(false);
        }

        private async Task DeleteAsync(HttpContextBase context)
        {
            Camera camera = await FindAsync(context).ConfigureAwait(false);
            await Server.Cameras.RemoveAsync(camera.Id, context.Token).ConfigureAwait(false);
            await Store.DeleteAsync(camera.Id, context.Token).ConfigureAwait(false);
            Server.Cameras.Storage.DeleteAll(camera.Id);
            Server.Authorization.Invalidate();
            Server.Logging.Info("[Cameras] " + RouteHelpers.Context(context).PrincipalName + " deleted " + camera.Name);
            await RouteHelpers.NoContentAsync(context).ConfigureAwait(false);
        }

        private async Task DiscoverAsync(HttpContextBase context)
        {
            if (!Server.Settings.Discovery.Enable) throw ApiException.Conflict("Discovery is turned off in settings.");
            List<DiscoveredCamera> found = await new OnvifDiscovery(Server.Logging).DiscoverAsync(Server.Settings.Discovery.TimeoutMs, context.Token).ConfigureAwait(false);
            foreach (DiscoveredCamera camera in found)
            {
                CameraQuery query = new CameraQuery { Search = camera.Hostname, MaxResults = 1000 };
                EnumerationResult<Camera> matches = await Store.EnumerateAsync(query, context.Token).ConfigureAwait(false);
                camera.AlreadyAdded = matches.Objects.Exists(c => String.Equals(c.Hostname, camera.Hostname, StringComparison.OrdinalIgnoreCase));
            }

            await RouteHelpers.JsonAsync(context, 200, EnumerationResult<DiscoveredCamera>.Build(new EnumerationQuery { MaxResults = 256 }, found.Count, 0, found, null)).ConfigureAwait(false);
        }

        private async Task ProbeAsync(HttpContextBase context)
        {
            OnvifProbeRequest request = RouteHelpers.Body<OnvifProbeRequest>(context);
            Camera? camera = await StoredCameraAsync(context, request.CameraId).ConfigureAwait(false);
            string host = request.Hostname ?? camera?.Hostname ?? throw new ArgumentException("Hostname is required.");
            bool useStored = request.Password == null && SameHost(camera, host);
            OnvifClient client = new OnvifClient(host, request.OnvifPort ?? camera?.OnvifPort ?? 80, request.Username ?? (useStored ? camera?.Username : null),
                request.Password ?? (useStored ? StoredPassword(camera) : null), Server.Settings.Media.ProbeTimeoutMs);
            await RouteHelpers.JsonAsync(context, 200, await client.ProbeAsync(context.Token).ConfigureAwait(false)).ConfigureAwait(false);
        }

        private async Task TestAsync(HttpContextBase context)
        {
            StreamTestRequest request = RouteHelpers.Body<StreamTestRequest>(context);
            Uri url = StreamUrl.Parse(request.Url);
            Camera? camera = await StoredCameraAsync(context, request.CameraId).ConfigureAwait(false);
            string target = request.Url!.Trim();
            if (String.IsNullOrEmpty(url.UserInfo))
            {
                bool useStored = request.Password == null && SameHost(camera, url.Host);
                target = StreamUrl.WithCredentials(target, request.Username ?? (useStored ? camera?.Username : null), request.Password ?? (useStored ? StoredPassword(camera) : null));
            }

            await RouteHelpers.JsonAsync(context, 200, await Server.Cameras.Inspector.TestAsync(target, context.Token).ConfigureAwait(false)).ConfigureAwait(false);
        }

        private async Task SnapshotAsync(HttpContextBase context)
        {
            Camera camera = await FindAsync(context).ConfigureAwait(false);
            string file = Path.Combine(Path.GetTempPath(), "wink-" + Guid.NewGuid().ToString("N") + ".jpg");
            try
            {
                await Server.Cameras.Inspector.SnapshotAsync(CameraStreams.Main(camera, Server.Protector), file, context.Token).ConfigureAwait(false);
                byte[] jpeg = await File.ReadAllBytesAsync(file, context.Token).ConfigureAwait(false);
                context.Response.StatusCode = 200;
                context.Response.ContentType = "image/jpeg";
                context.Response.Headers["Cache-Control"] = "no-store";
                await context.Response.Send(jpeg, context.Token).ConfigureAwait(false);
            }
            finally
            {
                if (File.Exists(file)) File.Delete(file);
            }
        }

        private async Task LiveAsync(HttpContextBase context)
        {
            Camera camera = await FindAsync(context).ConfigureAwait(false);
            if (!camera.Active) throw ApiException.Conflict("Turn the camera on to watch it.");
            string quality = RouteHelpers.Query(context, "quality") ?? "low";
            if (quality != "low" && quality != "high") throw new ArgumentException("Query parameter 'quality' must be low or high.");
            string key = await Server.Cameras.Live.EnsureAsync(camera, quality == "high", context.Token).ConfigureAwait(false);
            MediaLink link = Server.Tickets.Create(RouteHelpers.Context(context), MediaTicketKindEnum.Live, camera.Id, key, "/live/" + LiveStreamManager.Playlist, MediaRoutes.PlaylistType);
            await RouteHelpers.JsonAsync(context, 200, link).ConfigureAwait(false);
        }

        private void Apply(Camera body, Camera camera)
        {
            string? newPassword = body.Password;
            string? newUsername = Clean(body.Username);
            List<string> knownHosts = Hosts(camera);

            // Stored URLs never hold credentials. When someone pastes a URL that does, move them to their own fields.
            camera.MainStreamUrl = TakeCredentials(Clean(body.MainStreamUrl), ref newUsername, ref newPassword);
            camera.SubStreamUrl = TakeCredentials(Clean(body.SubStreamUrl), ref newUsername, ref newPassword);
            camera.Name = body.Name;
            camera.Location = Clean(body.Location);
            camera.Manufacturer = Clean(body.Manufacturer);
            camera.Model = Clean(body.Model);
            camera.Hostname = Clean(body.Hostname) ?? (camera.MainStreamUrl == null ? null : StreamUrl.Parse(camera.MainStreamUrl).Host);
            camera.OnvifPort = body.OnvifPort;
            camera.Username = newUsername;
            camera.RecordingMode = body.RecordingMode;
            camera.RetentionDays = body.RetentionDays;
            camera.AudioEnabled = body.AudioEnabled;
            camera.MotionEnabled = body.MotionEnabled || body.RecordingMode == RecordingModeEnum.Motion;
            camera.MotionSensitivity = body.MotionSensitivity;
            camera.AnalysisEnabled = body.AnalysisEnabled;
            camera.Active = body.Active;

            // Otherwise anyone who can edit a camera could point it at their own machine and receive the stored password.
            if (newPassword == null && camera.HasPassword && Hosts(camera).Exists(h => !knownHosts.Contains(h, StringComparer.OrdinalIgnoreCase)))
                throw new ArgumentException("Enter the camera password again, because the camera address changed.");
            if (newPassword != null) camera.PasswordEncrypted = newPassword.Length < 1 ? null : Server.Protector.Protect(CameraStreams.PasswordPurpose, newPassword);
        }

        private static string? TakeCredentials(string? url, ref string? username, ref string? password)
        {
            if (url == null) return null;
            Uri parsed = StreamUrl.Parse(url);
            if (!String.IsNullOrEmpty(parsed.UserInfo))
            {
                string[] parts = parsed.UserInfo.Split(':', 2);
                username ??= Uri.UnescapeDataString(parts[0]);
                if (parts.Length > 1 && String.IsNullOrEmpty(password)) password = Uri.UnescapeDataString(parts[1]);
            }

            return StreamUrl.WithoutCredentials(parsed);
        }

        private async Task<Camera?> StoredCameraAsync(HttpContextBase context, string? cameraId)
        {
            if (String.IsNullOrWhiteSpace(cameraId)) return null;
            return await Store.ReadAsync(cameraId, context.Token).ConfigureAwait(false) ?? throw ApiException.NotFound("Camera", cameraId);
        }

        private static List<string> Hosts(Camera camera)
        {
            List<string> hosts = new List<string>();
            if (camera.Hostname != null) hosts.Add(camera.Hostname);
            if (camera.MainStreamUrl != null) hosts.Add(StreamUrl.Parse(camera.MainStreamUrl).Host);
            if (camera.SubStreamUrl != null) hosts.Add(StreamUrl.Parse(camera.SubStreamUrl).Host);
            return hosts;
        }

        private static bool SameHost(Camera? camera, string host)
        {
            // Never send a stored password to a host other than the one it was saved for.
            if (camera == null) return false;
            if (String.Equals(camera.Hostname, host, StringComparison.OrdinalIgnoreCase)) return true;
            return camera.MainStreamUrl != null && String.Equals(StreamUrl.Parse(camera.MainStreamUrl).Host, host, StringComparison.OrdinalIgnoreCase);
        }

        private string? StoredPassword(Camera? camera)
        {
            return camera == null ? null : Server.Protector.Unprotect(CameraStreams.PasswordPurpose, camera.PasswordEncrypted);
        }

        private static string? Clean(string? value)
        {
            return String.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        #endregion
    }
}

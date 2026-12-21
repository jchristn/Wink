namespace Wink.Server.Routes
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Threading.Tasks;
    using Wink.Core.Cameras;
    using Wink.Core.Cameras.Devices;
    using Wink.Core.Database.Interfaces;
    using Wink.Core.Enums;
    using Wink.Core.Models;
    using Wink.Core.Requests;
    using Wink.Core.Responses;
    using Wink.Core.Settings;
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
            routes.Add(HttpMethod.POST, BasePath + "/probe", RequestTypeEnum.Authenticated, ProbeAsync,
                Describe("probeCamera", "Read a camera over ONVIF", "Returns the manufacturer, model, and stream URLs.", typeof(OnvifProbeRequest), 200, typeof(OnvifProbeResult)));
            routes.Add(HttpMethod.POST, BasePath + "/test", RequestTypeEnum.Authenticated, TestAsync,
                Describe("testStream", "Open a stream", "Returns the codec and picture size, or why the stream could not be opened.", typeof(StreamTestRequest), 200, typeof(StreamTestResult)));
            RegisterRead(routes, RequestTypeEnum.Authenticated);
            routes.Add(HttpMethod.POST, BasePath + "/clocks", RequestTypeEnum.Authenticated, ClocksAsync,
                RouteRegistrar.Meta("setCameraClocks", "Set every camera clock", Tag, "Saves the time zone of the household in settings, and sets the clock of every active camera to it. Wink then keeps them set when Cameras.KeepClocksSet is on.")
                    .WithRequestBody(RouteRegistrar.Body(typeof(CameraClocksRequest), "Time zone."))
                    .WithResponse(200, RouteRegistrar.Json("One result per camera.", typeof(List<CameraClockResult>))));
            routes.Add(HttpMethod.POST, BasePath, RequestTypeEnum.Authenticated, CreateAsync, Describe("createCamera", "Create a camera", "Recording starts at once when the camera is active.", typeof(Camera), 201, typeof(Camera)));
            routes.Add(HttpMethod.PUT, BasePath + "/{id}", RequestTypeEnum.Authenticated, UpdateAsync, Describe("updateCamera", "Change a camera", "Replaces the editable fields and restarts the camera. Leave Password null to keep it.", typeof(Camera), 200, typeof(Camera)));
            routes.Add(HttpMethod.DELETE, BasePath + "/{id}", RequestTypeEnum.Authenticated, DeleteAsync, DescribeDelete("Deletes the camera with its recordings, events, and snapshots. Saved clips are kept. A camera that is still on the network is found again: turn it off instead to hide it."));
            routes.Add(HttpMethod.GET, BasePath + "/{id}/timeline", RequestTypeEnum.Authenticated, TimelineAsync,
                RouteRegistrar.Meta("getCameraTimeline", "See what was recorded", Tag, "Returns the parts of the range that have video, the events in it, and the oldest and newest video of the camera.")
                    .WithParameter(OpenApiParameterMetadata.Query("fromUtc", "Start.", true, OpenApiSchemaMetadata.String("date-time")))
                    .WithParameter(OpenApiParameterMetadata.Query("toUtc", "End, at most 49 hours after the start.", true, OpenApiSchemaMetadata.String("date-time")))
                    .WithResponse(200, RouteRegistrar.Json("Timeline.", typeof(TimelineResponse))));
            routes.Add(HttpMethod.POST, BasePath + "/{id}/playback", RequestTypeEnum.Authenticated, PlaybackAsync,
                Describe("startPlayback", "Play recorded video", "Returns a temporary HLS link that plays the recordings of the range one after the other. The range is one hour when ToUtc is missing, and two hours at most. Use Spans to turn the position of the player into a time. The recording in progress can be played as far as it is written. With Follow, the playlist of a range that is still being recorded grows until the end of the range, at most 10 minutes from now, and Growing says so. Quality low plays the camera's smaller stream, recorded when Recording.LowQuality is on, with the main stream where it is missing; Qualities lists what the range has, with bit rates.", typeof(PlaybackRequest), 200, typeof(PlaybackLink))
                    .WithResponse(404, RouteRegistrar.Error("Nothing was recorded in this range.")));
            routes.Add(HttpMethod.GET, BasePath + "/{id}/device", RequestTypeEnum.Authenticated, DeviceAsync,
                RouteRegistrar.Meta("getCameraDevice", "Read the camera itself", Tag, "Asks the camera now, over ONVIF and its manufacturer's interface (Hikvision, Dahua, or Axis), for its details, the text on its picture, and its clock, and says what Wink can change.")
                    .WithResponse(200, RouteRegistrar.Json("Device.", typeof(CameraDevice))));
            routes.Add(HttpMethod.PUT, BasePath + "/{id}/device", RequestTypeEnum.Authenticated, ChangeDeviceAsync,
                RouteRegistrar.Meta("changeCameraDevice", "Change the camera itself", Tag, "Changes the text on the picture, and sets the clock to the time zone of the household. Leave Label null to keep it.")
                    .WithRequestBody(RouteRegistrar.Body(typeof(CameraDeviceRequest), "Changes."))
                    .WithResponse(200, RouteRegistrar.Json("Device afterwards.", typeof(CameraDevice)))
                    .WithResponse(502, RouteRegistrar.Error("The camera did not answer, refused, or cannot make the change.")));
            routes.Add(HttpMethod.POST, BasePath + "/{id}/sign-in", RequestTypeEnum.Authenticated, SignInAsync,
                Describe("signInToCamera", "Sign in to a camera", "Reads the manufacturer, model, and streams of the camera over ONVIF, saves them with the name and password, and starts recording.", typeof(CameraSignInRequest), 200, typeof(Camera))
                    .WithResponse(502, RouteRegistrar.Error("The camera did not answer or refused the sign-in.")));
            routes.Add(HttpMethod.POST, BasePath + "/{id}/preview", RequestTypeEnum.Authenticated, PreviewAsync,
                Describe("previewCamera", "See a camera before setting it up", "Signs in with the given user name and password without saving them, and returns a temporary HLS link to the low-resolution stream. Without a password, tries the stored one, or no sign-in. The stream stops when nobody watches or when the camera is set up.", typeof(CameraPreviewRequest), 200, typeof(MediaLink))
                    .WithResponse(502, RouteRegistrar.Error("The camera did not answer, refused the sign-in, or sent no video.")));
            routes.Add(HttpMethod.GET, BasePath + "/{id}/snapshot", RequestTypeEnum.Authenticated, SnapshotAsync,
                RouteRegistrar.Meta("getCameraSnapshot", "Take a picture", Tag, "Returns a JPEG taken now.").WithResponse(200, OpenApiResponseMetadata.Binary("Picture.", "image/jpeg")).WithResponse(502, RouteRegistrar.Error("The camera did not answer.")));
            routes.Add(HttpMethod.POST, BasePath + "/{id}/live", RequestTypeEnum.Authenticated, LiveAsync,
                RouteRegistrar.Meta("startLiveView", "Watch live", Tag, "Starts the stream if needed and returns a temporary HLS link. Set quality to high for the full-quality stream. The stream stops when nobody watches.")
                    .WithParameter(OpenApiParameterMetadata.Query("quality", "low (default) or high.", false, OpenApiSchemaMetadata.String()))
                    .WithResponse(200, RouteRegistrar.Json("Link.", typeof(MediaLink))).WithResponse(502, RouteRegistrar.Error("The camera did not answer.")));
        }

        #endregion

        #region Private-Methods

        private async Task CreateAsync(HttpContextBase context)
        {
            RequestContext ctx = RouteHelpers.Context(context);
            Camera body = RouteHelpers.Body<Camera>(context);
            Camera camera = new Camera();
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
            Server.Cameras.Open.ForgetCamera(camera.Id);
            Server.Cameras.Storage.DeleteAll(camera.Id);
            Server.Logging.Info("[Cameras] " + RouteHelpers.Context(context).PrincipalName + " deleted " + camera.Name);
            await RouteHelpers.NoContentAsync(context).ConfigureAwait(false);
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

        private async Task PreviewAsync(HttpContextBase context)
        {
            CameraPreviewRequest request = RouteHelpers.Body<CameraPreviewRequest>(context);
            CameraSignInRequest signIn = new CameraSignInRequest();
            signIn.Username = String.IsNullOrWhiteSpace(request.Username) ? null : request.Username;
            signIn.Password = String.IsNullOrEmpty(request.Password) ? null : request.Password;

            // The camera is read and filled in only in memory. Nothing is stored until the sign-in.
            Camera camera = await Server.Setup.SignInAsync(await FindAsync(context).ConfigureAwait(false), signIn, context.Token).ConfigureAwait(false);
            string key = await Server.Cameras.Live.EnsurePreviewAsync(camera, context.Token).ConfigureAwait(false);
            MediaLink link = Server.Tickets.Create(RouteHelpers.Context(context), MediaTicketKindEnum.Live, camera.Id, key, "/live/" + LiveStreamManager.Playlist, MediaRoutes.PlaylistType);
            await RouteHelpers.JsonAsync(context, 200, link).ConfigureAwait(false);
        }

        private async Task SignInAsync(HttpContextBase context)
        {
            CameraSignInRequest request = RouteHelpers.Body<CameraSignInRequest>(context);
            Camera camera = await Server.Setup.SignInAsync(await FindAsync(context).ConfigureAwait(false), request, context.Token).ConfigureAwait(false);
            await Store.UpdateAsync(camera, context.Token).ConfigureAwait(false);
            await Server.Cameras.ApplyAsync(camera, context.Token).ConfigureAwait(false);
            Server.Logging.Info("[Cameras] " + RouteHelpers.Context(context).PrincipalName + " signed in to " + camera.Name);
            await RouteHelpers.JsonAsync(context, 200, await FindAsync(context).ConfigureAwait(false)).ConfigureAwait(false);
        }

        private async Task DeviceAsync(HttpContextBase context)
        {
            Camera camera = await FindAsync(context).ConfigureAwait(false);
            await RouteHelpers.JsonAsync(context, 200, await Server.Devices.ReadAsync(camera, context.Token).ConfigureAwait(false)).ConfigureAwait(false);
        }

        private async Task ChangeDeviceAsync(HttpContextBase context)
        {
            Camera camera = await FindAsync(context).ConfigureAwait(false);
            CameraDeviceRequest request = RouteHelpers.Body<CameraDeviceRequest>(context);
            CameraDevice device = await Server.Devices.ChangeAsync(camera, request, context.Token).ConfigureAwait(false);
            Server.Logging.Info("[Cameras] " + RouteHelpers.Context(context).PrincipalName + " changed " + camera.Name + " on the camera itself");
            await RouteHelpers.JsonAsync(context, 200, device).ConfigureAwait(false);
        }

        private async Task ClocksAsync(HttpContextBase context)
        {
            CameraClocksRequest request = RouteHelpers.Body<CameraClocksRequest>(context);
            if (PosixTimeZone.Find(request.TimeZone) == null) throw new ArgumentException("'" + request.TimeZone + "' is not a time zone such as America/Los_Angeles.");
            WinkSettings settings = Server.SettingsManager.GetMasked().Settings;
            settings.Cameras.TimeZone = request.TimeZone;
            await Server.SettingsManager.UpdateAsync(settings, context.Token).ConfigureAwait(false);
            Server.Logging.Info("[Cameras] " + RouteHelpers.Context(context).PrincipalName + " set the time zone of the cameras to " + request.TimeZone);
            await RouteHelpers.JsonAsync(context, 200, await Server.Devices.SetClocksAsync(context.Token).ConfigureAwait(false)).ConfigureAwait(false);
        }

        private async Task TimelineAsync(HttpContextBase context)
        {
            Camera camera = await FindAsync(context).ConfigureAwait(false);
            RecordingQuery range = QueryBinder.Bind<RecordingQuery>(context);
            if (range.FromUtc == null || range.ToUtc == null) throw new ArgumentException("Query parameters 'fromUtc' and 'toUtc' are required.");
            await RouteHelpers.JsonAsync(context, 200, await Server.Playback.TimelineAsync(camera.Id, range.FromUtc.Value, range.ToUtc.Value, context.Token).ConfigureAwait(false)).ConfigureAwait(false);
        }

        private async Task PlaybackAsync(HttpContextBase context)
        {
            Camera camera = await FindAsync(context).ConfigureAwait(false);
            PlaybackRequest request = RouteHelpers.Body<PlaybackRequest>(context);
            if (request.FromUtc == DateTime.MinValue) throw new ArgumentException("FromUtc is required.");
            DateTime fromUtc = request.FromUtc.ToUniversalTime();
            DateTime toUtc = request.ToUtc?.ToUniversalTime() ?? fromUtc.AddHours(1);
            if (request.Follow && toUtc > DateTime.UtcNow + PlaybackService.MaxFollow) toUtc = DateTime.UtcNow + PlaybackService.MaxFollow;
            string quality = (request.Quality ?? "high").Trim().ToLowerInvariant();
            if (quality != "high" && quality != "low") throw new ArgumentException("Quality must be high or low.");
            PlaybackPlan plan = await Server.Playback.PlanAsync(camera.Id, fromUtc, toUtc, quality == "low", context.Token).ConfigureAwait(false);
            List<PlaybackSpan> spans = plan.Spans;
            if (spans.Count < 1) throw new ApiException(ApiErrorEnum.NotFound, 404, "Nothing was recorded in this range.");
            PlaybackSpan newest = spans[spans.Count - 1];
            bool growing = request.Follow && PlaybackService.IsGrowing(newest.StartUtc.AddSeconds(newest.DurationSeconds), toUtc);
            string range = fromUtc.Ticks.ToString(CultureInfo.InvariantCulture) + "-" + toUtc.Ticks.ToString(CultureInfo.InvariantCulture)
                + (growing ? "-" + MediaRoutes.FollowMark : String.Empty) + (plan.Low ? "-" + MediaRoutes.LowMark : String.Empty);
            MediaLink link = Server.Tickets.Create(RouteHelpers.Context(context), MediaTicketKindEnum.Playback, camera.Id, range, "/playback/" + MediaRoutes.PlaybackPlaylist, MediaRoutes.PlaylistType);
            List<PlaybackQuality> qualities = new List<PlaybackQuality> { new PlaybackQuality { Name = "high", BitsPerSecond = plan.HighBitsPerSecond ?? 0 } };
            if (plan.LowBitsPerSecond != null) qualities.Add(new PlaybackQuality { Name = "low", BitsPerSecond = plan.LowBitsPerSecond.Value });
            await RouteHelpers.JsonAsync(context, 200, new PlaybackLink
            {
                Url = link.Url, ExpiresUtc = link.ExpiresUtc, ContentType = MediaRoutes.PlaylistType, FromUtc = fromUtc, ToUtc = toUtc, Spans = spans, Growing = growing,
                Quality = plan.Low ? "low" : "high", Qualities = qualities
            }).ConfigureAwait(false);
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
            camera.FirmwareVersion = Clean(body.FirmwareVersion);
            camera.SerialNumber = Clean(body.SerialNumber);
            camera.Hostname = Clean(body.Hostname) ?? (camera.MainStreamUrl == null ? null : StreamUrl.Parse(camera.MainStreamUrl).Host);
            if (camera.Hostname == camera.DetectedHostname) camera.DetectedHostname = null;
            camera.OnvifPort = body.OnvifPort;
            camera.Username = newUsername;
            camera.RecordingMode = body.RecordingMode;
            camera.AudioEnabled = body.AudioEnabled;
            camera.MotionEnabled = body.MotionEnabled || body.RecordingMode == RecordingModeEnum.Motion;
            camera.MotionSensitivity = body.MotionSensitivity;
            if (body.MotionZones != null && !MotionDetector.IsValidZones(body.MotionZones))
                throw new ArgumentException("MotionZones must be null or " + MotionDetector.ZoneCells + " characters of 0 and 1, one per cell of a grid of " + MotionDetector.ZoneColumns + " columns and " + MotionDetector.ZoneRows + " rows.");
            if (body.MotionZones != null && body.MotionZones.IndexOf('1') < 0) throw new ArgumentException("Choose at least one part of the picture to watch.");
            camera.MotionZones = body.MotionZones;
            camera.StillRetentionHours = body.StillRetentionHours;
            camera.AnalysisEnabled = body.AnalysisEnabled;
            camera.Active = body.Active;
            camera.IsNew = false;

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

namespace Test.Shared
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Wink.Core.Cameras;
    using Wink.Core.Database;
    using Wink.Core.Enums;
    using Wink.Core.Models;
    using Wink.Core.Requests;
    using Wink.Core.Responses;
    using Wink.Server.Classes;

    /// <summary>
    /// System, sign-in, settings, and request history routes over HTTP.
    /// </summary>
    public static class ServerSuite
    {
        private const string _Id = "Server";

        /// <summary>
        /// Build the suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Create()
        {
            return new TestSuiteDescriptor(_Id, "REST server", new TestCaseDescriptor[]
            {
                new TestCaseDescriptor(_Id, "Anonymous", "Health and documentation need no sign-in, and everything else does", AnonymousAsync),
                new TestCaseDescriptor(_Id, "SignIn", "Sign in, look up the caller, refresh, and sign out", SignInAsync),
                new TestCaseDescriptor(_Id, "RateLimit", "Repeated wrong passwords are refused for a minute, and are audited", RateLimitAsync),
                new TestCaseDescriptor(_Id, "SettingsRoutes", "Secrets in settings are masked", SettingsRoutesAsync),
                new TestCaseDescriptor(_Id, "History", "Requests are captured without secrets, and lists accept both GET and POST", HistoryAsync),
                new TestCaseDescriptor(_Id, "Cors", "Browsers on another origin may call the API", CorsAsync),
                new TestCaseDescriptor(_Id, "MotionSettings", "A camera keeps its motion area and still-video time, and bad areas are refused", MotionSettingsAsync),
                new TestCaseDescriptor(_Id, "Heatmap", "The motion heatmap keeps the window the client asked for, has a row per camera, and refuses a bad window", HeatmapAsync),
                new TestCaseDescriptor(_Id, "StillVideo", "Old video without motion is deleted, video near motion or not watched stays, and the estimate counts it", StillVideoAsync)
            });
        }

        private static async Task AnonymousAsync(CancellationToken ct)
        {
            ServerFixture f = await ServerFixture.SharedAsync(ct).ConfigureAwait(false);

            HealthResponse health = await f.JsonAsync<HealthResponse>(HttpMethod.Get, "/v1.0/api/health", null, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.Equal(ServerVersion.Value, health.Version, "version");
            string openApi = await f.ExpectAsync(HttpMethod.Get, "/openapi.json", null, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
            JsonElement camera = JsonDocument.Parse(openApi).RootElement.GetProperty("paths").GetProperty("/api/v1/cameras").GetProperty("post").GetProperty("requestBody")
                .GetProperty("content").GetProperty("application/json").GetProperty("schema").GetProperty("properties");
            Check.True(camera.TryGetProperty("Password", out _), "the camera body documents Password");
            Check.True(!camera.TryGetProperty("LastSeenUtc", out _), "the camera body leaves out fields the server sets");

            HashSet<string> open = new HashSet<string> { "/", "/v1.0/api/health" };
            int closed = 0;
            foreach (string route in f.Server.Routes)
            {
                string[] parts = route.Split(' ', 2);
                string path = parts[1];
                Check.True(openApi.Contains("\"" + path + "\""), path + " is documented");
                if (open.Contains(path) || (parts[0] == "POST" && path == "/v1.0/token")) continue;
                string url = path.Replace("{id}", "x").Replace("{ticket}", "x").Replace("{file}", "x").Replace("{key}", "x");

                // Public links to clips need no sign-in: an unknown link is not found.
                bool shared = path.StartsWith("/api/v1/shared/", StringComparison.Ordinal);
                await f.ExpectAsync(new HttpMethod(parts[0]), url, null, null, shared ? HttpStatusCode.NotFound : HttpStatusCode.Unauthorized, ct).ConfigureAwait(false);
                if (shared) continue;
                closed++;
            }

            Check.True(closed > 50, "checked " + closed + " closed routes");
        }

        private static async Task SignInAsync(CancellationToken ct)
        {
            ServerFixture f = await ServerFixture.SharedAsync(ct).ConfigureAwait(false);
            string admin = await f.AdminAsync(ct).ConfigureAwait(false);

            PrincipalDetails me = await f.JsonAsync<PrincipalDetails>(HttpMethod.Get, "/v1.0/token/details", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.True(me.PrincipalName == ServerFixture.AdminEmail && !me.PasswordIsDefault, "caller");
            TokenResponse next = await f.JsonAsync<TokenResponse>(HttpMethod.Post, "/v1.0/token/refresh", admin, null, HttpStatusCode.Created, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Get, "/v1.0/token", admin, null, HttpStatusCode.Unauthorized, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Get, "/v1.0/token", next.Token, null, HttpStatusCode.NoContent, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Delete, "/v1.0/token", next.Token, null, HttpStatusCode.NoContent, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Get, "/v1.0/token", next.Token, null, HttpStatusCode.Unauthorized, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Post, "/v1.0/token", null, "{", HttpStatusCode.BadRequest, ct).ConfigureAwait(false);

            using (HttpRequestMessage mixed = new HttpRequestMessage(HttpMethod.Get, "/v1.0/token"))
            {
                mixed.Headers.Add("x-token", "b");
                mixed.Headers.Add("x-access-key", "a");
                using (HttpResponseMessage response = await f.Http.SendAsync(mixed, ct).ConfigureAwait(false)) Check.Equal(HttpStatusCode.Unauthorized, response.StatusCode, "two sign-in methods at once");
            }
        }

        private static async Task RateLimitAsync(CancellationToken ct)
        {
            using (ServerFixture f = await ServerFixture.StartAsync(s => s.Security.MaxFailedSignInsPerMinute = 3, null, ct).ConfigureAwait(false))
            {
                string token = await f.AdminAsync(ct).ConfigureAwait(false);
                TokenRequest wrong = new TokenRequest { Email = ServerFixture.AdminEmail, Password = "nope" };
                for (int i = 0; i < 3; i++) await f.ExpectAsync(HttpMethod.Post, "/v1.0/token", null, wrong, HttpStatusCode.Unauthorized, ct).ConfigureAwait(false);
                await f.ExpectAsync(HttpMethod.Post, "/v1.0/token", null, wrong, HttpStatusCode.TooManyRequests, ct).ConfigureAwait(false);
                wrong.Password = ServerFixture.AdminPassword;
                await f.ExpectAsync(HttpMethod.Post, "/v1.0/token", null, wrong, HttpStatusCode.TooManyRequests, ct).ConfigureAwait(false);
                EnumerationResult<AuditRecord> audit = new EnumerationResult<AuditRecord>();
                for (int i = 0; i < 50 && audit.TotalRecords < 3; i++)
                {
                    await Task.Delay(50, ct).ConfigureAwait(false);
                    audit = await f.JsonAsync<EnumerationResult<AuditRecord>>(HttpMethod.Get, "/api/v1/audit?eventType=LoginFailure", token, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                }

                Check.Equal(3L, audit.TotalRecords, "audit records");
            }
        }

        private static async Task SettingsRoutesAsync(CancellationToken ct)
        {
            ServerFixture f = await ServerFixture.SharedAsync(ct).ConfigureAwait(false);
            string admin = await f.AdminAsync(ct).ConfigureAwait(false);

            string text = await f.ExpectAsync(HttpMethod.Get, "/v1.0/settings", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.True(!text.Contains(f.Settings.Settings.Security.EncryptionKey!), "masked");
        }

        private static async Task HistoryAsync(CancellationToken ct)
        {
            ServerFixture f = await ServerFixture.SharedAsync(ct).ConfigureAwait(false);
            string admin = await f.AdminAsync(ct).ConfigureAwait(false);

            string marker = "marker" + Guid.NewGuid().ToString("N");
            await f.ExpectAsync(HttpMethod.Get, "/api/v1/cameras?search=" + marker, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.True(await f.Server.FlushRequestHistoryAsync(5000, ct).ConfigureAwait(false), "flushed");
            EnumerationResult<RequestHistoryEntry> page = await f.JsonAsync<EnumerationResult<RequestHistoryEntry>>(HttpMethod.Post, "/v1.0/api/request-history/enumerate", admin, new RequestHistoryQuery { MaxResults = 1000 }, HttpStatusCode.OK, ct).ConfigureAwait(false);
            RequestHistoryEntry entry = page.Objects.First(e => e.Path.Contains("cameras") && (e.Url ?? String.Empty).Contains(marker));
            string full = await f.ExpectAsync(HttpMethod.Get, "/v1.0/api/request-history/" + entry.Id, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.True(!full.Contains(admin), "the token is not stored");
            foreach (RequestHistoryEntry signIn in page.Objects.Where(e => e.Path == "/v1.0/token"))
            {
                string stored = await f.ExpectAsync(HttpMethod.Get, "/v1.0/api/request-history/" + signIn.Id, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(!stored.Contains(ServerFixture.AdminPassword), "the password is not stored");
            }

            await f.ExpectAsync(HttpMethod.Get, "/v1.0/api/request-history?ordering=sideways", admin, null, HttpStatusCode.BadRequest, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Get, "/v1.0/api/request-history/summary", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
        }

        private static async Task CorsAsync(CancellationToken ct)
        {
            ServerFixture f = await ServerFixture.SharedAsync(ct).ConfigureAwait(false);

            using (HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Options, "/api/v1/cameras"))
            {
                request.Headers.Add("Origin", "http://127.0.0.1:8801");
                request.Headers.Add("Access-Control-Request-Method", "PUT");
                using (HttpResponseMessage response = await f.Http.SendAsync(request, ct).ConfigureAwait(false))
                {
                    Check.Equal(HttpStatusCode.NoContent, response.StatusCode, "preflight");
                    Check.Equal("*", response.Headers.GetValues("Access-Control-Allow-Origin").Single(), "origin");
                }
            }
        }

        private static async Task MotionSettingsAsync(CancellationToken ct)
        {
            ServerFixture f = await ServerFixture.SharedAsync(ct).ConfigureAwait(false);
            string admin = await f.AdminAsync(ct).ConfigureAwait(false);
            string top = new string('1', MotionDetector.ZoneColumns) + new string('0', MotionDetector.ZoneCells - MotionDetector.ZoneColumns);
            Camera body = new Camera { Name = "Motion area", MainStreamUrl = "rtsp://127.0.0.1:9/none", Active = false, MotionSensitivity = 70, MotionZones = top, StillRetentionHours = 24 };
            Camera created = await f.JsonAsync<Camera>(HttpMethod.Post, "/api/v1/cameras", admin, body, HttpStatusCode.Created, ct).ConfigureAwait(false);
            Check.True(created.MotionZones == top && created.StillRetentionHours == 24 && created.MotionSensitivity == 70, "created with an area");
            Camera read = await f.JsonAsync<Camera>(HttpMethod.Get, "/api/v1/cameras/" + created.Id, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.True(read.MotionZones == top && read.StillRetentionHours == 24, "read back");

            read.MotionZones = new string('1', MotionDetector.ZoneCells);
            read.StillRetentionHours = null;
            Camera whole = await f.JsonAsync<Camera>(HttpMethod.Put, "/api/v1/cameras/" + created.Id, admin, read, HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.True(whole.MotionZones == null && whole.StillRetentionHours == null, "every cell is the whole picture, and all video is kept");

            foreach (string bad in new string[] { "101", new string('2', MotionDetector.ZoneCells), new string('0', MotionDetector.ZoneCells) })
            {
                await f.ExpectAsync(HttpMethod.Put, "/api/v1/cameras/" + created.Id, admin, "{\"Name\":\"Motion area\",\"MainStreamUrl\":\"rtsp://127.0.0.1:9/none\",\"Active\":false,\"MotionZones\":\"" + bad + "\"}", HttpStatusCode.BadRequest, ct).ConfigureAwait(false);
            }

            read.StillRetentionHours = -5;
            Check.True(read.StillRetentionHours == 0, "hours are at least 0");
            await f.ExpectAsync(HttpMethod.Delete, "/api/v1/cameras/" + created.Id, admin, null, HttpStatusCode.NoContent, ct).ConfigureAwait(false);
        }

        private static async Task StillVideoAsync(CancellationToken ct)
        {
            using (ServerFixture f = await ServerFixture.StartAsync(s => s.Recording.MotionPaddingSeconds = 10, null, ct).ConfigureAwait(false))
            {
                string admin = await f.AdminAsync(ct).ConfigureAwait(false);
                Camera camera = await f.JsonAsync<Camera>(HttpMethod.Post, "/api/v1/cameras", admin, new Camera { Name = "Yard", MainStreamUrl = "rtsp://127.0.0.1:9/none", Active = false, StillRetentionHours = 1 }, HttpStatusCode.Created, ct).ConfigureAwait(false);
                DatabaseDriverBase database = f.Server.Context.Database;
                DateTime start = DateTime.UtcNow.AddHours(-3);

                Recording quiet = await AddSegmentAsync(f, camera, start, false, true, ct).ConfigureAwait(false);
                Recording beforeMotion = await AddSegmentAsync(f, camera, start.AddMinutes(1), false, true, ct).ConfigureAwait(false);
                Recording motion = await AddSegmentAsync(f, camera, start.AddMinutes(2), true, true, ct).ConfigureAwait(false);
                Recording unwatched = await AddSegmentAsync(f, camera, start.AddMinutes(10), false, false, ct).ConfigureAwait(false);
                Recording recent = await AddSegmentAsync(f, camera, DateTime.UtcNow.AddMinutes(-20), false, true, ct).ConfigureAwait(false);
                CameraEvent cameraEvent = await database.Events.CreateAsync(new CameraEvent { CameraId = camera.Id, EventType = CameraEventTypeEnum.Motion, StartUtc = start.AddMinutes(2).AddSeconds(5) }, ct).ConfigureAwait(false);
                await database.Events.SetEndAsync(cameraEvent.Id, start.AddMinutes(2).AddSeconds(30), 0.4, ct).ConfigureAwait(false);

                Check.Equal(1, await f.Server.Context.Retention.RunAsync(ct).ConfigureAwait(false), "removed");
                List<string> left = (await database.Recordings.EnumerateAsync(new RecordingQuery { CameraId = camera.Id, MaxResults = 100 }, ct).ConfigureAwait(false)).Objects.Select(r => r.Id).ToList();
                Check.True(!left.Contains(quiet.Id), "old video without motion is gone");
                Check.True(left.Contains(beforeMotion.Id), "the segment that ends seconds before the motion stays");
                Check.True(left.Contains(motion.Id) && left.Contains(unwatched.Id) && left.Contains(recent.Id), "motion, unwatched, and recent video stay");
                Check.True(!File.Exists(f.Server.Context.Cameras.Storage.Resolve(quiet.FilePath!)) && File.Exists(f.Server.Context.Cameras.Storage.Resolve(recent.FilePath!)), "files");

                TimelineResponse timeline = await f.JsonAsync<TimelineResponse>(HttpMethod.Get, "/api/v1/cameras/" + camera.Id + "/timeline?fromUtc=" + start.AddMinutes(-5).ToString("O") + "&toUtc=" + DateTime.UtcNow.ToString("O"), admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                // The database keeps times to the microsecond or millisecond, and Linux and Windows clocks are finer than that.
                Check.True(timeline.Spans.Count == 3 && Math.Abs((timeline.Spans[0].StartUtc - beforeMotion.StartUtc).TotalMilliseconds) < 1, "the timeline shows the gap: " + timeline.Spans.Count + " spans");

                OverviewResponse overview = await f.JsonAsync<OverviewResponse>(HttpMethod.Get, "/api/v1/overview", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(overview.RecordingBytesPerHour != null && overview.RecordingBytesNeeded != null, "estimate");
                Check.True(overview.RecordingBytesNeeded!.Value < overview.RecordingBytesPerHour!.Value * overview.RecordingRetentionHours, "video without motion needs less space: " + overview.RecordingBytesNeeded + " of " + (overview.RecordingBytesPerHour * overview.RecordingRetentionHours));
                Check.True(overview.FreeBytes == null || overview.RecordingHoursAvailable != null, "hours that fit");
            }
        }

        private static async Task HeatmapAsync(CancellationToken ct)
        {
            ServerFixture f = await ServerFixture.SharedAsync(ct).ConfigureAwait(false);
            string admin = await f.AdminAsync(ct).ConfigureAwait(false);
            Camera camera = await f.JsonAsync<Camera>(HttpMethod.Post, "/api/v1/cameras", admin, new Camera { Name = "Heatmap porch", MainStreamUrl = "rtsp://127.0.0.1:9/none", Active = false }, HttpStatusCode.Created, ct).ConfigureAwait(false);
            DateTime from = DateTime.UtcNow.AddHours(-2);
            from = new DateTime(from.Year, from.Month, from.Day, from.Hour, 30, 0, DateTimeKind.Utc);
            CameraEvent motion = await f.Server.Context.Database.Events.CreateAsync(new CameraEvent { CameraId = camera.Id, EventType = CameraEventTypeEnum.Motion, StartUtc = from.AddMinutes(7) }, ct).ConfigureAwait(false);
            await f.Server.Context.Database.Events.SetEndAsync(motion.Id, from.AddMinutes(8), 0.5, ct).ConfigureAwait(false);

            string window = "fromUtc=" + Uri.EscapeDataString(from.ToString("O")) + "&toUtc=" + Uri.EscapeDataString(from.AddHours(1).ToString("O"));
            EventHeatmap heatmap = await f.JsonAsync<EventHeatmap>(HttpMethod.Get, "/api/v1/events/heatmap?" + window + "&bucketMinutes=5", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.True(heatmap.Buckets.Count == 12 && heatmap.Buckets[0].BucketStartUtc == from, "12 buckets from the half hour: " + heatmap.Buckets.Count);
            EventHeatmapRow row = heatmap.Cameras.Single(c => c.CameraId == camera.Id);
            Check.True(row.Cells[1].Count == 1 && row.Cells[1].MotionSeconds == 60.0, "the event is in the second bucket");

            EventHeatmap one = await f.JsonAsync<EventHeatmap>(HttpMethod.Get, "/api/v1/events/heatmap?" + window + "&bucketMinutes=5&cameraId=" + camera.Id, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.True(one.Cameras.Count == 1, "one camera");

            await f.ExpectAsync(HttpMethod.Get, "/api/v1/events/heatmap?fromUtc=" + Uri.EscapeDataString(from.ToString("O")) + "&toUtc=" + Uri.EscapeDataString(from.AddHours(-1).ToString("O")), admin, null, HttpStatusCode.BadRequest, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Get, "/api/v1/events/heatmap?" + window + "&bucketMinutes=x", admin, null, HttpStatusCode.BadRequest, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Get, "/api/v1/events/heatmap?fromUtc=" + Uri.EscapeDataString(from.AddDays(-30).ToString("O")) + "&bucketMinutes=1", admin, null, HttpStatusCode.BadRequest, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Delete, "/api/v1/cameras/" + camera.Id, admin, null, HttpStatusCode.NoContent, ct).ConfigureAwait(false);
        }

        private static async Task<Recording> AddSegmentAsync(ServerFixture f, Camera camera, DateTime start, bool motion, bool watched, CancellationToken ct)
        {
            Recording recording = new Recording { CameraId = camera.Id, StartUtc = start, EndUtc = start.AddMinutes(1), DurationMs = 60000, SizeBytes = 1000000, HasMotion = motion, MotionWatched = watched };
            recording.FilePath = MediaStorage.RecordingPath(camera.Id, recording.Id, start);
            string file = f.Server.Context.Cameras.Storage.Resolve(recording.FilePath);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            await File.WriteAllBytesAsync(file, new byte[16], ct).ConfigureAwait(false);
            return await f.Server.Context.Database.Recordings.CreateAsync(recording, ct).ConfigureAwait(false);
        }
    }
}

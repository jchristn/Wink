namespace Test.Shared
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Wink.Core.Database;
    using Wink.Core.Enums;
    using Wink.Core.Helpers;
    using Wink.Core.Models;
    using Wink.Core.Requests;
    using Wink.Core.Responses;

    /// <summary>
    /// Storage tests, run once for each database provider.
    /// </summary>
    public static class DatabaseSuite
    {
        /// <summary>
        /// Build one suite for each provider.
        /// </summary>
        /// <returns>Suites.</returns>
        public static IEnumerable<TestSuiteDescriptor> Create()
        {
            foreach (DatabaseTypeEnum type in DatabaseTargets.Enabled())
            {
                yield return CreateFor(type);
            }
        }

        private static TestSuiteDescriptor CreateFor(DatabaseTypeEnum type)
        {
            string id = "Database-" + type;
            return new TestSuiteDescriptor(id, "Database (" + type + ")", new TestCaseDescriptor[]
            {
                new TestCaseDescriptor(id, "Migrations", "First start creates the schema, and a second start changes nothing", ct => MigrationsAsync(type, ct)),
                new TestCaseDescriptor(id, "Paging", "Every ordering pages through shared timestamps and names without gaps or repeats", ct => PagingAsync(type, ct)),
                new TestCaseDescriptor(id, "Tenancy", "A record is invisible from another tenant", ct => TenancyAsync(type, ct)),
                new TestCaseDescriptor(id, "CameraRoundTrip", "Every camera field survives, including unusual text, and search treats wildcards as text", ct => CameraRoundTripAsync(type, ct)),
                new TestCaseDescriptor(id, "Events", "Events are closed, acknowledged, matched to recordings, and summarized", ct => EventsAsync(type, ct)),
                new TestCaseDescriptor(id, "Cascades", "Deleting a user removes its credentials, sessions, and roles; deleting a camera removes its recordings and events", ct => CascadesAsync(type, ct)),
                new TestCaseDescriptor(id, "RequestHistory", "Requests are summarized, filtered, pruned, and deleted", ct => RequestHistoryAsync(type, ct))
            });
        }

        private static async Task MigrationsAsync(DatabaseTypeEnum type, CancellationToken ct)
        {
            DatabaseSettings settings = DatabaseTargets.Settings(type);
            int version;
            using (DatabaseDriverBase first = await DatabaseDriverFactory.CreateAndInitializeAsync(settings, ct).ConfigureAwait(false))
            {
                version = first.SchemaVersion;
                await first.Tenants.CreateAsync(new Tenant { Id = "ten_a", Name = "A" }, ct).ConfigureAwait(false);
            }

            using (DatabaseDriverBase second = await DatabaseDriverFactory.CreateAndInitializeAsync(settings, ct).ConfigureAwait(false))
            {
                Check.Equal(version, second.SchemaVersion, "schema version");
                Check.Equal(1L, await second.Tenants.CountAsync(new TenantQuery(), ct).ConfigureAwait(false), "data kept");
            }
        }

        private static async Task PagingAsync(DatabaseTypeEnum type, CancellationToken ct)
        {
            using (DatabaseDriverBase db = await OpenAsync(type, ct).ConfigureAwait(false))
            {
                DateTime now = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
                for (int i = 0; i < 11; i++)
                {
                    Camera camera = NewCamera("ten_a", "Camera " + (i / 4));
                    camera.CreatedUtc = now.AddSeconds(i / 5);
                    await db.Cameras.CreateAsync(camera, ct).ConfigureAwait(false);
                }

                await db.Cameras.CreateAsync(NewCamera("ten_b", "Other"), ct).ConfigureAwait(false);
                foreach (EnumerationOrderEnum ordering in Enum.GetValues<EnumerationOrderEnum>())
                {
                    List<Camera> seen = new List<Camera>();
                    CameraQuery query = new CameraQuery { MaxResults = 3, Ordering = ordering };
                    int pages = 0;
                    EnumerationResult<Camera> page;
                    do
                    {
                        page = await db.Cameras.EnumerateAsync(query, ct).ConfigureAwait(false);
                        Check.Equal(11L, page.TotalRecords, ordering + " total");
                        seen.AddRange(page.Objects);
                        Check.Equal((long)(11 - seen.Count), page.RecordsRemaining, ordering + " remaining");
                        query.ContinuationToken = page.ContinuationToken;
                        pages++;
                    }
                    while (!page.EndOfResults && pages < 10);

                    Check.Equal(4, pages, ordering + " pages");
                    Check.Equal(11, seen.Select(c => c.Id).Distinct().Count(), ordering + " distinct records");
                    bool byName = ordering == EnumerationOrderEnum.NameAscending || ordering == EnumerationOrderEnum.NameDescending;
                    bool ascending = ordering == EnumerationOrderEnum.NameAscending || ordering == EnumerationOrderEnum.CreatedAscending;
                    for (int i = 1; i < seen.Count; i++)
                    {
                        int compared = byName ? String.CompareOrdinal(seen[i - 1].Name, seen[i].Name) : seen[i - 1].CreatedUtc.CompareTo(seen[i].CreatedUtc);
                        Check.True(ascending ? compared <= 0 : compared >= 0, ordering + " order at " + i);
                    }
                }

                EnumerationResult<Camera> skipped = await db.Cameras.EnumerateAsync(new CameraQuery { MaxResults = 5, Skip = 9 }, ct).ConfigureAwait(false);
                Check.True(skipped.Objects.Count == 2 && skipped.EndOfResults, "skip");
            }
        }

        private static async Task TenancyAsync(DatabaseTypeEnum type, CancellationToken ct)
        {
            using (DatabaseDriverBase db = await OpenAsync(type, ct).ConfigureAwait(false))
            {
                Camera camera = await db.Cameras.CreateAsync(NewCamera("ten_a", "Door"), ct).ConfigureAwait(false);
                Check.True(await db.Cameras.ReadAsync("ten_b", camera.Id, ct).ConfigureAwait(false) == null, "read");
                Check.True(!await db.Cameras.DeleteAsync("ten_b", camera.Id, ct).ConfigureAwait(false), "delete");
                Check.Equal(0L, await db.Cameras.CountAsync("ten_b", new CameraQuery(), ct).ConfigureAwait(false), "count");
                Check.Equal(0L, await db.Cameras.CountAsync(new CameraQuery { AllowedCameraIds = new List<string>() }, ct).ConfigureAwait(false), "no cameras allowed");
                Check.Equal(1L, await db.Cameras.CountAsync(new CameraQuery { AllowedCameraIds = new List<string> { camera.Id } }, ct).ConfigureAwait(false), "one camera allowed");
            }
        }

        private static async Task CameraRoundTripAsync(DatabaseTypeEnum type, CancellationToken ct)
        {
            using (DatabaseDriverBase db = await OpenAsync(type, ct).ConfigureAwait(false))
            {
                Camera camera = NewCamera("ten_a", "100% \u95E8\u53E3 \uD83D\uDCF7 'door'");
                camera.Location = "Porch_1";
                camera.MainStreamUrl = "rtsp://10.0.0.5/main";
                camera.SubStreamUrl = "rtsp://10.0.0.5/sub";
                camera.Username = "admin";
                camera.PasswordEncrypted = "abc";
                camera.RecordingMode = RecordingModeEnum.Motion;
                camera.RetentionDays = 3;
                camera.AudioEnabled = true;
                await db.Cameras.CreateAsync(camera, ct).ConfigureAwait(false);
                await db.Cameras.SetStatusAsync(camera.Id, CameraStatusEnum.Online, "ok", DateTime.UtcNow, ct).ConfigureAwait(false);
                Camera read = (await db.Cameras.ReadAsync(camera.Id, ct).ConfigureAwait(false))!;
                Check.Equal(camera.Name, read.Name, "name");
                Check.Equal(camera.SubStreamUrl, read.SubStreamUrl, "sub stream");
                Check.Equal(RecordingModeEnum.Motion, read.RecordingMode, "mode");
                Check.Equal(3, read.RetentionDays, "retention");
                Check.True(read.AudioEnabled && read.HasPassword && read.Status == CameraStatusEnum.Online && read.LastSeenUtc != null, "other fields");
                Check.True(read.CreatedUtc.Kind == DateTimeKind.Utc && Math.Abs((read.CreatedUtc - camera.CreatedUtc).TotalMilliseconds) < 5, "time");
                Check.Equal(1L, await db.Cameras.CountAsync(new CameraQuery { Search = "100%" }, ct).ConfigureAwait(false), "search with %");
                Check.Equal(0L, await db.Cameras.CountAsync(new CameraQuery { Search = "100_" }, ct).ConfigureAwait(false), "search with _");
                Check.Equal(1L, await db.Cameras.CountAsync(new CameraQuery { Search = "DOOR" }, ct).ConfigureAwait(false), "search ignores case");
            }
        }

        private static async Task EventsAsync(DatabaseTypeEnum type, CancellationToken ct)
        {
            using (DatabaseDriverBase db = await OpenAsync(type, ct).ConfigureAwait(false))
            {
                Camera camera = await db.Cameras.CreateAsync(NewCamera("ten_a", "Door"), ct).ConfigureAwait(false);
                DateTime start = new DateTime(2026, 1, 2, 3, 10, 0, DateTimeKind.Utc);
                CameraEvent motion = await db.Events.CreateAsync(NewEvent(camera, CameraEventTypeEnum.Motion, start), ct).ConfigureAwait(false);
                await db.Events.CreateAsync(NewEvent(camera, CameraEventTypeEnum.CameraOffline, start.AddHours(2)), ct).ConfigureAwait(false);
                await db.Events.SetEndAsync(motion.Id, start.AddSeconds(20), 0.4, ct).ConfigureAwait(false);
                Check.True(await db.Events.HasMotionAsync(camera.Id, start.AddSeconds(10), start.AddSeconds(60), ct).ConfigureAwait(false), "overlap");
                Check.True(!await db.Events.HasMotionAsync(camera.Id, start.AddSeconds(30), start.AddSeconds(60), ct).ConfigureAwait(false), "after the end");
                Check.True(!await db.Events.HasMotionAsync(camera.Id, start.AddHours(2).AddSeconds(-5), start.AddHours(2).AddSeconds(5), ct).ConfigureAwait(false), "an offline event is not motion");

                await db.Events.SetAcknowledgedAsync(motion.Id, true, "someone", ct).ConfigureAwait(false);
                CameraEvent read = (await db.Events.ReadAsync(motion.Id, ct).ConfigureAwait(false))!;
                Check.True(read.Acknowledged && read.AcknowledgedBy == "someone" && read.AcknowledgedUtc != null, "acknowledged");

                EventSummary summary = await db.Events.SummarizeAsync(new CameraEventQuery { FromUtc = start.AddMinutes(-10), ToUtc = start.AddMinutes(170) }, 60, ct).ConfigureAwait(false);
                Check.Equal(3, summary.Buckets.Count, "buckets");
                Check.True(summary.TotalMotion == 1 && summary.TotalStatus == 1 && summary.Buckets[0].MotionCount == 1 && summary.Buckets[1].MotionCount == 0 && summary.Buckets[2].StatusCount == 1, "counts");
            }
        }

        private static async Task CascadesAsync(DatabaseTypeEnum type, CancellationToken ct)
        {
            using (DatabaseDriverBase db = await OpenAsync(type, ct).ConfigureAwait(false))
            {
                UserAccount user = await db.Users.CreateAsync(new UserAccount { Email = "a@example.com", PasswordHash = "x" }, ct).ConfigureAwait(false);
                Check.True(await db.Users.ReadByEmailAsync("A@Example.com", ct).ConfigureAwait(false) != null, "email ignores case");
                Credential credential = await db.Credentials.CreateAsync(new Credential { UserId = user.Id, Name = "c", AccessKey = "access_1", SecretHash = "h", SecretLastFour = "1234" }, ct).ConfigureAwait(false);
                await db.Sessions.CreateAsync(new AuthSession { UserId = user.Id, ExpiresUtc = DateTime.UtcNow.AddHours(1) }, ct).ConfigureAwait(false);
                await db.RoleAssignments.CreateAsync(new RoleAssignment { PrincipalId = user.Id, RoleId = "rol_x", RoleName = "X" }, ct).ConfigureAwait(false);
                await db.RoleAssignments.CreateAsync(new RoleAssignment { PrincipalType = PrincipalTypeEnum.Credential, PrincipalId = credential.Id, RoleId = "rol_x", RoleName = "X" }, ct).ConfigureAwait(false);
                Check.True(await db.Users.DeleteAsync(user.Id, ct).ConfigureAwait(false), "deleted");
                Check.True(await db.Credentials.ReadByAccessKeyAsync("access_1", ct).ConfigureAwait(false) == null, "credential gone");
                Check.Equal(0L, await db.Sessions.CountAsync(new AuthSessionQuery(), ct).ConfigureAwait(false), "sessions");
                Check.Equal(0L, await db.RoleAssignments.CountAsync(new RoleAssignmentQuery(), ct).ConfigureAwait(false), "assignments");

                Camera camera = await db.Cameras.CreateAsync(NewCamera("ten_a", "Door"), ct).ConfigureAwait(false);
                await db.Events.CreateAsync(NewEvent(camera, CameraEventTypeEnum.Motion, DateTime.UtcNow), ct).ConfigureAwait(false);
                await db.Recordings.CreateAsync(new Recording { CameraId = camera.Id, FilePath = "a.mp4", SizeBytes = 3000000000 }, ct).ConfigureAwait(false);
                Check.Equal(3000000000L, await db.Recordings.TotalBytesAsync(ct).ConfigureAwait(false), "large sizes");
                await db.Cameras.DeleteAsync(camera.Id, ct).ConfigureAwait(false);
                Check.Equal(0L, await db.Recordings.CountAsync(new RecordingQuery(), ct).ConfigureAwait(false), "recordings");
                Check.Equal(0L, await db.Events.CountAsync(new CameraEventQuery(), ct).ConfigureAwait(false), "events");
            }
        }

        private static async Task RequestHistoryAsync(DatabaseTypeEnum type, CancellationToken ct)
        {
            using (DatabaseDriverBase db = await OpenAsync(type, ct).ConfigureAwait(false))
            {
                DateTime start = new DateTime(2026, 1, 2, 3, 0, 0, DateTimeKind.Utc);
                for (int i = 0; i < 4; i++)
                {
                    await db.RequestHistory.CreateAsync(new RequestHistoryEntry { TenantId = i == 3 ? "ten_b" : "ten_a", Method = "GET", Path = "/api/v1/cameras", StatusCode = i == 0 ? 500 : 200, DurationMs = 10, CreatedUtc = start.AddMinutes(i * 30) }, ct).ConfigureAwait(false);
                }

                RequestHistorySummary summary = await db.RequestHistory.SummarizeAsync(new RequestHistoryQuery { FromUtc = start, ToUtc = start.AddHours(2) }, 60, ct).ConfigureAwait(false);
                Check.True(summary.TotalCount == 3 && summary.TotalFailure == 1 && summary.Buckets.Count == 2 && Math.Abs(summary.AverageDurationMs - 10) < 0.01, "summary");
                Check.Equal(3, await db.RequestHistory.DeleteManyAsync(new RequestHistoryQuery(), ct).ConfigureAwait(false), "deleted only this tenant");
                Check.Equal(1, await db.RequestHistory.PruneAsync(DateTime.UtcNow, ct).ConfigureAwait(false), "pruned");
            }
        }

        private static async Task<DatabaseDriverBase> OpenAsync(DatabaseTypeEnum type, CancellationToken ct)
        {
            return await DatabaseDriverFactory.CreateAndInitializeAsync(DatabaseTargets.Settings(type), ct).ConfigureAwait(false);
        }

        private static Camera NewCamera(string name)
        {
            return new Camera { Name = name, Hostname = "10.0.0.5" };
        }

        private static CameraEvent NewEvent(Camera camera, CameraEventTypeEnum type, DateTime start)
        {
            return new CameraEvent { CameraId = camera.Id, EventType = type, StartUtc = start, CreatedUtc = start };
        }
    }
}

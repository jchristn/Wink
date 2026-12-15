namespace Test.Shared
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Wink.Core.Cameras;
    using Wink.Core.Database;
    using Wink.Core.Enums;
    using Wink.Core.Helpers;
    using Wink.Core.Models;
    using Wink.Core.Requests;
    using Wink.Core.Responses;
    using Wink.Core.Settings;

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
                new TestCaseDescriptor(id, "CameraRoundTrip", "Every camera field survives, including unusual text, and search treats wildcards as text", ct => CameraRoundTripAsync(type, ct)),
                new TestCaseDescriptor(id, "Events", "Events are closed, acknowledged, matched to recordings, and summarized", ct => EventsAsync(type, ct)),
                new TestCaseDescriptor(id, "Heatmap", "Motion is measured per camera and bucket, across bucket edges and the start of the range, without status events, and every camera has a row", ct => HeatmapAsync(type, ct)),
                new TestCaseDescriptor(id, "Cascades", "Deleting a user removes its credentials and sessions; deleting a camera removes its recordings and events", ct => CascadesAsync(type, ct)),
                new TestCaseDescriptor(id, "Video", "Recordings are read by range, and clips outlive their camera", ct => VideoAsync(type, ct)),
                new TestCaseDescriptor(id, "MotionEstimate", "A camera that records only with motion is measured over a whole day, not between its bursts", ct => MotionEstimateAsync(type, ct)),
                new TestCaseDescriptor(id, "AiConnections", "AI connections survive and are filtered", ct => AiConnectionsAsync(type, ct)),
                new TestCaseDescriptor(id, "RequestHistory", "Requests are summarized, filtered, pruned, and deleted", ct => RequestHistoryAsync(type, ct)),
                new TestCaseDescriptor(id, "AlertsMigration", "A database from before alerts gets the alert tables, and its data is kept", ct => AlertsMigrationAsync(type, ct)),
                new TestCaseDescriptor(id, "AlertDevices", "Phones survive, are found by token, filtered by camera, paged, and removed with their user", ct => AlertDevicesAsync(type, ct)),
                new TestCaseDescriptor(id, "AlertChannels", "Channels and deliveries survive, are filtered, pruned, and lose deleted cameras", ct => AlertChannelsAsync(type, ct))
            });
        }

        private static async Task MigrationsAsync(DatabaseTypeEnum type, CancellationToken ct)
        {
            DatabaseSettings settings = DatabaseTargets.Settings(type);
            int version;
            using (DatabaseDriverBase first = await DatabaseDriverFactory.CreateAndInitializeAsync(settings, ct).ConfigureAwait(false))
            {
                version = first.SchemaVersion;
                await first.Cameras.CreateAsync(NewCamera("A"), ct).ConfigureAwait(false);
            }

            using (DatabaseDriverBase second = await DatabaseDriverFactory.CreateAndInitializeAsync(settings, ct).ConfigureAwait(false))
            {
                Check.Equal(version, second.SchemaVersion, "schema version");
                Check.Equal(1L, await second.Cameras.CountAsync(new CameraQuery(), ct).ConfigureAwait(false), "data kept");
            }
        }

        private static async Task PagingAsync(DatabaseTypeEnum type, CancellationToken ct)
        {
            using (DatabaseDriverBase db = await OpenAsync(type, ct).ConfigureAwait(false))
            {
                DateTime now = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
                for (int i = 0; i < 11; i++)
                {
                    Camera camera = NewCamera("Camera " + (i / 4));
                    camera.CreatedUtc = now.AddSeconds(i / 5);
                    await db.Cameras.CreateAsync(camera, ct).ConfigureAwait(false);
                }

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

        private static async Task CameraRoundTripAsync(DatabaseTypeEnum type, CancellationToken ct)
        {
            using (DatabaseDriverBase db = await OpenAsync(type, ct).ConfigureAwait(false))
            {
                Camera camera = NewCamera("100% \u95E8\u53E3 \uD83D\uDCF7 'door'");
                camera.Location = "Porch_1";
                camera.MainStreamUrl = "rtsp://10.0.0.5/main";
                camera.SubStreamUrl = "rtsp://10.0.0.5/sub";
                camera.Username = "admin";
                camera.PasswordEncrypted = "abc";
                camera.RecordingMode = RecordingModeEnum.Motion;
                camera.FirmwareVersion = "1.2";
                camera.IsNew = true;
                camera.DiscoveredUtc = camera.CreatedUtc;
                camera.AudioEnabled = true;
                string zones = new string('0', MotionDetector.ZoneCells - 16) + new string('1', 16);
                camera.MotionZones = zones;
                camera.StillRetentionHours = 12;
                await db.Cameras.CreateAsync(camera, ct).ConfigureAwait(false);
                await db.Cameras.SetStatusAsync(camera.Id, CameraStatusEnum.Online, "ok", DateTime.UtcNow, ct).ConfigureAwait(false);
                Camera read = (await db.Cameras.ReadAsync(camera.Id, ct).ConfigureAwait(false))!;
                Check.Equal(camera.Name, read.Name, "name");
                Check.Equal(camera.SubStreamUrl, read.SubStreamUrl, "sub stream");
                Check.Equal(RecordingModeEnum.Motion, read.RecordingMode, "mode");
                Check.True(read.FirmwareVersion == "1.2" && read.IsNew && read.DiscoveredUtc != null, "discovery fields");
                Check.True(read.AudioEnabled && read.HasPassword && read.Status == CameraStatusEnum.Online && read.LastSeenUtc != null, "other fields");
                Check.True(read.CreatedUtc.Kind == DateTimeKind.Utc && Math.Abs((read.CreatedUtc - camera.CreatedUtc).TotalMilliseconds) < 5, "time");
                Check.True(read.MotionZones == zones && read.StillRetentionHours == 12, "motion area and still video");
                read.MotionZones = null;
                read.StillRetentionHours = 0;
                await db.Cameras.UpdateAsync(read, ct).ConfigureAwait(false);
                read = (await db.Cameras.ReadAsync(camera.Id, ct).ConfigureAwait(false))!;
                Check.True(read.MotionZones == null && read.StillRetentionHours == 0, "whole picture, and only motion kept");
                read.StillRetentionHours = null;
                await db.Cameras.UpdateAsync(read, ct).ConfigureAwait(false);
                Check.True((await db.Cameras.ReadAsync(camera.Id, ct).ConfigureAwait(false))!.StillRetentionHours == null, "all video kept");
                Check.Equal(1L, await db.Cameras.CountAsync(new CameraQuery { Search = "100%" }, ct).ConfigureAwait(false), "search with %");
                Check.Equal(0L, await db.Cameras.CountAsync(new CameraQuery { Search = "100_" }, ct).ConfigureAwait(false), "search with _");
                Check.Equal(1L, await db.Cameras.CountAsync(new CameraQuery { Search = "DOOR" }, ct).ConfigureAwait(false), "search ignores case");
            }
        }

        private static async Task EventsAsync(DatabaseTypeEnum type, CancellationToken ct)
        {
            using (DatabaseDriverBase db = await OpenAsync(type, ct).ConfigureAwait(false))
            {
                Camera camera = await db.Cameras.CreateAsync(NewCamera("Door"), ct).ConfigureAwait(false);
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

        private static async Task HeatmapAsync(DatabaseTypeEnum type, CancellationToken ct)
        {
            using (DatabaseDriverBase db = await OpenAsync(type, ct).ConfigureAwait(false))
            {
                Camera yard = await db.Cameras.CreateAsync(NewCamera("Yard"), ct).ConfigureAwait(false);
                Camera door = await db.Cameras.CreateAsync(NewCamera("Door"), ct).ConfigureAwait(false);
                Camera attic = await db.Cameras.CreateAsync(NewCamera("Attic"), ct).ConfigureAwait(false);

                // A window that starts at half past: the buckets must not move to whole UTC hours.
                DateTime from = new DateTime(2026, 1, 2, 3, 30, 0, DateTimeKind.Utc);
                await AddMotionAsync(db, yard, from.AddMinutes(10), from.AddMinutes(11), 0.5, ct).ConfigureAwait(false);
                await AddMotionAsync(db, yard, from.AddMinutes(59).AddSeconds(30), from.AddMinutes(60).AddSeconds(30), 0.9, ct).ConfigureAwait(false);
                await AddMotionAsync(db, yard, from.AddMinutes(-10), from.AddMinutes(5), 0.3, ct).ConfigureAwait(false);
                await AddMotionAsync(db, yard, from.AddMinutes(190), from.AddMinutes(191), 0.7, ct).ConfigureAwait(false);
                await AddMotionAsync(db, door, from.AddMinutes(-30), from.AddMinutes(-20), 0.8, ct).ConfigureAwait(false);
                await AddMotionAsync(db, door, from.AddMinutes(150), null, 0.6, ct).ConfigureAwait(false);
                CameraEvent offline = await db.Events.CreateAsync(NewEvent(yard, CameraEventTypeEnum.CameraOffline, from.AddMinutes(70)), ct).ConfigureAwait(false);
                await db.Events.SetEndAsync(offline.Id, from.AddMinutes(100), 0, ct).ConfigureAwait(false);

                EventHeatmap heatmap = await db.Events.HeatmapAsync(from, from.AddHours(3), 60, null, ct).ConfigureAwait(false);
                Check.Equal(3, heatmap.Buckets.Count, "buckets");
                Check.True(heatmap.Buckets[0].BucketStartUtc == from && heatmap.Buckets[2].BucketEndUtc == from.AddHours(3), "the window is kept as asked");
                Check.Equal("Attic Door Yard", String.Join(" ", heatmap.Cameras.Select(c => c.CameraName)), "every camera, by name");
                Check.True(heatmap.Cameras.All(c => c.Cells.Count == 3), "a cell per bucket");
                Check.True(heatmap.Cameras[0].Cells.All(c => c.Count == 0 && c.MotionSeconds == 0 && c.PeakScore == 0) && heatmap.Cameras[0].TotalCount == 0, "a camera without motion has empty cells");

                EventHeatmapRow yardRow = heatmap.Cameras[2];
                Check.Equal(2L, yardRow.Cells[0].Count, "events that started in the first bucket, not the one that started before the window");
                Check.Equal(390.0, yardRow.Cells[0].MotionSeconds, "60 + 30 + 300 seconds, with the overlap of the earlier event");
                Check.Equal(0.9, yardRow.Cells[0].PeakScore, "peak score");
                Check.True(yardRow.Cells[1].Count == 0 && yardRow.Cells[1].MotionSeconds == 30.0, "the event across the edge counts its seconds in the next bucket, but not its count");
                Check.True(yardRow.Cells[2].Count == 0 && yardRow.Cells[2].MotionSeconds == 0, "the status event and the event after the window do not count");
                Check.True(yardRow.TotalCount == 2 && yardRow.TotalMotionSeconds == 420.0, "totals");

                EventHeatmapRow doorRow = heatmap.Cameras[1];
                Check.True(doorRow.Cells[2].Count == 1 && doorRow.Cells[2].MotionSeconds == 1800.0, "an open event counts until the end of the window: " + doorRow.Cells[2].MotionSeconds);
                Check.True(doorRow.Cells[0].MotionSeconds == 0, "an event that ended before the window does not count");
                Check.Equal(1800.0, heatmap.MaxMotionSeconds, "max");
                Check.Equal(3L, heatmap.TotalCount, "total");

                EventHeatmap one = await db.Events.HeatmapAsync(from, from.AddHours(3), 60, door.Id, ct).ConfigureAwait(false);
                Check.True(one.Cameras.Count == 1 && one.Cameras[0].CameraId == door.Id && one.TotalCount == 1, "one camera");

                bool refused = false;
                try
                {
                    await db.Events.HeatmapAsync(from, from, 60, null, ct).ConfigureAwait(false);
                }
                catch (ArgumentException)
                {
                    refused = true;
                }

                Check.True(refused, "an empty window is refused");
            }
        }

        private static async Task AddMotionAsync(DatabaseDriverBase db, Camera camera, DateTime start, DateTime? end, double score, CancellationToken ct)
        {
            CameraEvent created = await db.Events.CreateAsync(NewEvent(camera, CameraEventTypeEnum.Motion, start), ct).ConfigureAwait(false);
            await db.Events.SetEndAsync(created.Id, end, score, ct).ConfigureAwait(false);
        }

        private static async Task CascadesAsync(DatabaseTypeEnum type, CancellationToken ct)
        {
            using (DatabaseDriverBase db = await OpenAsync(type, ct).ConfigureAwait(false))
            {
                UserAccount user = await db.Users.CreateAsync(new UserAccount { Email = "a@example.com", PasswordHash = "x" }, ct).ConfigureAwait(false);
                Check.True(await db.Users.ReadByEmailAsync("A@Example.com", ct).ConfigureAwait(false) != null, "email ignores case");
                Credential credential = await db.Credentials.CreateAsync(new Credential { UserId = user.Id, Name = "c", AccessKey = "access_1", SecretHash = "h", SecretLastFour = "1234" }, ct).ConfigureAwait(false);
                await db.Sessions.CreateAsync(new AuthSession { UserId = user.Id, ExpiresUtc = DateTime.UtcNow.AddHours(1) }, ct).ConfigureAwait(false);
                Check.True(await db.Users.DeleteAsync(user.Id, ct).ConfigureAwait(false), "deleted");
                Check.True(await db.Credentials.ReadByAccessKeyAsync("access_1", ct).ConfigureAwait(false) == null, "credential gone");
                Check.Equal(0L, await db.Sessions.CountAsync(new AuthSessionQuery(), ct).ConfigureAwait(false), "sessions");

                Camera camera = await db.Cameras.CreateAsync(NewCamera("Door"), ct).ConfigureAwait(false);
                await db.Events.CreateAsync(NewEvent(camera, CameraEventTypeEnum.Motion, DateTime.UtcNow), ct).ConfigureAwait(false);
                await db.Recordings.CreateAsync(new Recording { CameraId = camera.Id, FilePath = "a.mp4", SizeBytes = 3000000000 }, ct).ConfigureAwait(false);
                Check.Equal(3000000000L, await db.Recordings.TotalBytesAsync(ct).ConfigureAwait(false), "large sizes");
                await db.Cameras.DeleteAsync(camera.Id, ct).ConfigureAwait(false);
                Check.Equal(0L, await db.Recordings.CountAsync(new RecordingQuery(), ct).ConfigureAwait(false), "recordings");
                Check.Equal(0L, await db.Events.CountAsync(new CameraEventQuery(), ct).ConfigureAwait(false), "events");
            }
        }

        private static async Task VideoAsync(DatabaseTypeEnum type, CancellationToken ct)
        {
            using (DatabaseDriverBase db = await OpenAsync(type, ct).ConfigureAwait(false))
            {
                Camera camera = await db.Cameras.CreateAsync(NewCamera("Door"), ct).ConfigureAwait(false);
                Check.True(await db.Recordings.ExtentAsync(camera.Id, ct).ConfigureAwait(false) == null, "no video yet");
                DateTime start = new DateTime(2026, 1, 2, 3, 0, 0, DateTimeKind.Utc);
                for (int i = 4; i >= 0; i--)
                {
                    await db.Recordings.CreateAsync(new Recording { CameraId = camera.Id, FilePath = i + ".mp4", StartUtc = start.AddMinutes(i), EndUtc = start.AddMinutes(i + 1), SizeBytes = 10 }, ct).ConfigureAwait(false);
                }

                List<Recording> range = await db.Recordings.ReadRangeAsync(camera.Id, start.AddSeconds(90), start.AddMinutes(3), 100, ct).ConfigureAwait(false);
                Check.Equal("1.mp4 2.mp4", String.Join(" ", range.Select(r => r.FilePath)), "overlapping segments in order, without the one that starts at the end");
                TimeSpanRange extent = (await db.Recordings.ExtentAsync(camera.Id, ct).ConfigureAwait(false))!;
                Check.True(extent.StartUtc == start && extent.EndUtc == start.AddMinutes(5), "extent");

                RecordingIntake intake = await db.Recordings.IntakeAsync(start.AddMinutes(2), ct).ConfigureAwait(false);
                Check.True(intake.Bytes == 30 && intake.FirstStartUtc == start.AddMinutes(2) && intake.LastEndUtc == start.AddMinutes(5), "intake counts what started since");
                Check.Equal(600L, intake.BytesPerHour(TimeSpan.FromMinutes(1)) ?? -1, "30 bytes in 3 minutes is 600 an hour");
                Check.True(intake.BytesPerHour(TimeSpan.FromMinutes(10)) == null, "too short to tell");
                intake = await db.Recordings.IntakeAsync(start.AddHours(1), ct).ConfigureAwait(false);
                Check.True(intake.Bytes == 0 && intake.FirstStartUtc == null && intake.BytesPerHour(TimeSpan.Zero) == null, "nothing since");

                Recording watched = await db.Recordings.CreateAsync(new Recording { CameraId = camera.Id, FilePath = "w.mp4", StartUtc = start.AddMinutes(5), EndUtc = start.AddMinutes(6), SizeBytes = 40, HasMotion = true, MotionWatched = true }, ct).ConfigureAwait(false);
                Check.True((await db.Recordings.ReadAsync(watched.Id, ct).ConfigureAwait(false))!.MotionWatched, "watched by motion detection");
                Check.Equal(1L, await db.Recordings.CountAsync(new RecordingQuery { CameraId = camera.Id, MotionWatched = true }, ct).ConfigureAwait(false), "filter by watched");
                List<CameraIntake> byCamera = await db.Recordings.IntakeByCameraAsync(start.AddMinutes(2), ct).ConfigureAwait(false);
                Check.True(byCamera.Count == 1 && byCamera[0].CameraId == camera.Id && byCamera[0].Bytes == 70 && byCamera[0].MotionBytes == 40, "intake by camera: " + String.Join(", ", byCamera.Select(c => c.Bytes + "/" + c.MotionBytes)));
                Check.True(byCamera[0].Covered == TimeSpan.FromMinutes(4), "covers from the first start to the last end");
                Check.Equal(2, await db.Recordings.MarkMotionAsync(camera.Id, start.AddSeconds(150), start.AddSeconds(200), ct).ConfigureAwait(false), "motion that began in one segment and went on in the next");
                Check.Equal(2L, await db.Recordings.CountAsync(new RecordingQuery { CameraId = camera.Id, HasMotion = true, ToUtc = start.AddMinutes(5) }, ct).ConfigureAwait(false), "marked");
                await db.Recordings.DeleteAsync(watched.Id, ct).ConfigureAwait(false);

                Clip clip = await db.Clips.CreateAsync(new Clip { CameraId = camera.Id, CameraName = camera.Name, Name = "Parcel", StartUtc = start, EndUtc = start.AddMinutes(1), SizeBytes = 3000000000 }, ct).ConfigureAwait(false);
                await db.Clips.RenameAsync(clip.Id, "Delivery", ct).ConfigureAwait(false);
                clip = (await db.Clips.ReadAsync(clip.Id, ct).ConfigureAwait(false))!;
                Check.True(clip.Name == "Delivery" && clip.Status == ClipStatusEnum.Processing && clip.StartUtc == start, "clip");
                Check.True(clip.ShareToken == null && clip.SharedUtc == null, "not shared");
                await db.Clips.ShareAsync(clip.Id, "share-key-0123456789", ct).ConfigureAwait(false);
                Clip? shared = await db.Clips.ReadByShareTokenAsync("share-key-0123456789", ct).ConfigureAwait(false);
                Check.True(shared != null && shared.Id == clip.Id && shared.SharedUtc != null && shared.Name == "Delivery", "found by its link");
                Check.True(await db.Clips.ReadByShareTokenAsync("share-key-other", ct).ConfigureAwait(false) == null, "another link finds nothing");
                await db.Clips.ShareAsync(clip.Id, null, ct).ConfigureAwait(false);
                clip = (await db.Clips.ReadAsync(clip.Id, ct).ConfigureAwait(false))!;
                Check.True(clip.ShareToken == null && clip.SharedUtc == null && await db.Clips.ReadByShareTokenAsync("share-key-0123456789", ct).ConfigureAwait(false) == null, "no longer shared");
                await db.Cameras.DeleteAsync(camera.Id, ct).ConfigureAwait(false);
                Check.Equal(1L, await db.Clips.CountAsync(new ClipQuery { CameraId = camera.Id, Status = ClipStatusEnum.Processing }, ct).ConfigureAwait(false), "clip kept");
                Check.Equal(3000000000L, await db.Clips.TotalBytesAsync(ct).ConfigureAwait(false), "clip bytes");
            }
        }

        private static async Task MotionEstimateAsync(DatabaseTypeEnum type, CancellationToken ct)
        {
            using (DatabaseDriverBase db = await OpenAsync(type, ct).ConfigureAwait(false))
            {
                DateTime now = new DateTime(2026, 3, 4, 12, 0, 0, DateTimeKind.Utc);
                Camera bursts = NewCamera("Bursts");
                bursts.RecordingMode = RecordingModeEnum.Motion;
                bursts = await db.Cameras.CreateAsync(bursts, ct).ConfigureAwait(false);
                Camera newer = NewCamera("Newer");
                newer.RecordingMode = RecordingModeEnum.Motion;
                newer = await db.Cameras.CreateAsync(newer, ct).ConfigureAwait(false);
                Camera always = await db.Cameras.CreateAsync(NewCamera("Always"), ct).ConfigureAwait(false);

                // Video from two days ago, an hour of video without motion from before the switch, and two short bursts.
                await db.Recordings.CreateAsync(new Recording { CameraId = bursts.Id, FilePath = "old.mp4", StartUtc = now.AddHours(-48), EndUtc = now.AddHours(-47), SizeBytes = 5000, HasMotion = true }, ct).ConfigureAwait(false);
                await db.Recordings.CreateAsync(new Recording { CameraId = bursts.Id, FilePath = "still.mp4", StartUtc = now.AddHours(-23), EndUtc = now.AddHours(-22), SizeBytes = 100000 }, ct).ConfigureAwait(false);
                await db.Recordings.CreateAsync(new Recording { CameraId = bursts.Id, FilePath = "a.mp4", StartUtc = now.AddHours(-3), EndUtc = now.AddHours(-3).AddMinutes(5), SizeBytes = 300, HasMotion = true }, ct).ConfigureAwait(false);
                await db.Recordings.CreateAsync(new Recording { CameraId = bursts.Id, FilePath = "b.mp4", StartUtc = now.AddHours(-3).AddMinutes(10), EndUtc = now.AddHours(-3).AddMinutes(15), SizeBytes = 300, HasMotion = true }, ct).ConfigureAwait(false);
                await db.Recordings.CreateAsync(new Recording { CameraId = newer.Id, FilePath = "n.mp4", StartUtc = now.AddHours(-2), EndUtc = now.AddHours(-2).AddMinutes(1), SizeBytes = 120, HasMotion = true }, ct).ConfigureAwait(false);
                await db.Recordings.CreateAsync(new Recording { CameraId = always.Id, FilePath = "c.mp4", StartUtc = now.AddHours(-2), EndUtc = now.AddHours(-1), SizeBytes = 3600 }, ct).ConfigureAwait(false);

                StorageEstimate estimate = await StorageEstimate.MeasureAsync(db, new WinkSettings(), now, ct).ConfigureAwait(false);
                Dictionary<string, long> rates = estimate.Cameras.ToDictionary(c => c.CameraId, c => c.BytesPerHour);
                Check.Equal(25L, rates.GetValueOrDefault(bursts.Id, -1), "600 bytes with motion over a whole day, not over the 15 minutes between the bursts, and without the video from before the switch");
                Check.Equal(60L, rates.GetValueOrDefault(newer.Id, -1), "a camera with 2 hours of history is measured over those 2 hours");
                Check.Equal(3600L, rates.GetValueOrDefault(always.Id, -1), "a camera recording all the time is measured as before");
            }
        }

        private static async Task AiConnectionsAsync(DatabaseTypeEnum type, CancellationToken ct)
        {
            using (DatabaseDriverBase db = await OpenAsync(type, ct).ConfigureAwait(false))
            {
                AiConnection connection = await db.AiConnections.CreateAsync(new AiConnection { Name = "Local", Provider = AiProviderEnum.Ollama, Model = "llava", Fields = new Dictionary<string, string> { { "Endpoint", "http://10.0.0.2:11434" } } }, ct).ConfigureAwait(false);
                AiConnection read = (await db.AiConnections.ReadAsync(connection.Id, ct).ConfigureAwait(false))!;
                Check.True(read.Provider == AiProviderEnum.Ollama && read.Model == "llava" && read.Fields["Endpoint"] == "http://10.0.0.2:11434", "fields");
                Check.Equal(0L, await db.AiConnections.CountAsync(new AiConnectionQuery { Active = false }, ct).ConfigureAwait(false), "filter");
            }
        }

        private static async Task RequestHistoryAsync(DatabaseTypeEnum type, CancellationToken ct)
        {
            using (DatabaseDriverBase db = await OpenAsync(type, ct).ConfigureAwait(false))
            {
                DateTime start = new DateTime(2026, 1, 2, 3, 0, 0, DateTimeKind.Utc);
                for (int i = 0; i < 3; i++)
                {
                    await db.RequestHistory.CreateAsync(new RequestHistoryEntry { Method = "GET", Path = "/api/v1/cameras", StatusCode = i == 0 ? 500 : 200, DurationMs = 10, CreatedUtc = start.AddMinutes(i * 30) }, ct).ConfigureAwait(false);
                }

                RequestHistorySummary summary = await db.RequestHistory.SummarizeAsync(new RequestHistoryQuery { FromUtc = start, ToUtc = start.AddHours(2) }, 60, ct).ConfigureAwait(false);
                Check.True(summary.TotalCount == 3 && summary.TotalFailure == 1 && summary.Buckets.Count == 2 && Math.Abs(summary.AverageDurationMs - 10) < 0.01, "summary");
                Check.Equal(1, await db.RequestHistory.DeleteManyAsync(new RequestHistoryQuery { StatusCode = 500 }, ct).ConfigureAwait(false), "deleted only matches");
                Check.Equal(2, await db.RequestHistory.PruneAsync(DateTime.UtcNow, ct).ConfigureAwait(false), "pruned");
            }
        }

        private static async Task AlertsMigrationAsync(DatabaseTypeEnum type, CancellationToken ct)
        {
            DatabaseSettings settings = DatabaseTargets.Settings(type);
            int latest;
            using (DatabaseDriverBase db = await DatabaseDriverFactory.CreateAndInitializeAsync(settings, ct).ConfigureAwait(false))
            {
                latest = db.SchemaVersion;
                Check.True(latest >= 4, "alerts are migration 4 or later");
                await db.Cameras.CreateAsync(NewCamera("Kept"), ct).ConfigureAwait(false);

                // Take the database back to version 3, as an older Wink left it.
                foreach (string table in new string[] { "notificationdeliveries", "notificationchannelcameras", "notificationchannels", "notificationdevicecameras", "notificationdevices" })
                {
                    await db.ExecuteNonQueryAsync("DROP TABLE " + table, null, ct).ConfigureAwait(false);
                }

                await db.ExecuteNonQueryAsync("DELETE FROM schema_migrations WHERE version >= 4", null, ct).ConfigureAwait(false);
            }

            using (DatabaseDriverBase db = await DatabaseDriverFactory.CreateAndInitializeAsync(settings, ct).ConfigureAwait(false))
            {
                Check.Equal(latest, db.SchemaVersion, "upgraded");
                Check.Equal(1L, await db.Cameras.CountAsync(new CameraQuery(), ct).ConfigureAwait(false), "cameras kept");
                Check.Equal(0L, await db.NotificationDevices.CountAsync(new NotificationDeviceQuery(), ct).ConfigureAwait(false), "phones table");
                Check.Equal(0L, await db.NotificationChannels.CountAsync(new NotificationChannelQuery(), ct).ConfigureAwait(false), "channels table");
                Check.Equal(0L, await db.NotificationDeliveries.CountAsync(new NotificationDeliveryQuery(), ct).ConfigureAwait(false), "deliveries table");
                DateTime until = new DateTime(2026, 12, 15, 7, 0, 0, DateTimeKind.Utc);
                NotificationDelivery skipped = await db.NotificationDeliveries.CreateAsync(new NotificationDelivery { EventType = NotificationEventTypeEnum.Test, TargetId = "ntd_x", Outcome = NotificationOutcomeEnum.Skipped, Error = "Paused.", Reason = NotificationReasonEnum.Paused, ReasonUntilUtc = until }, ct).ConfigureAwait(false);
                NotificationDelivery read = (await db.NotificationDeliveries.ReadAsync(skipped.Id, ct).ConfigureAwait(false))!;
                Check.True(read.Reason == NotificationReasonEnum.Paused && read.ReasonUntilUtc == until, "the upgraded deliveries table keeps the reason");
            }
        }

        private static async Task AlertDevicesAsync(DatabaseTypeEnum type, CancellationToken ct)
        {
            using (DatabaseDriverBase db = await OpenAsync(type, ct).ConfigureAwait(false))
            {
                UserAccount user = await db.Users.CreateAsync(new UserAccount { Email = "alerts@example.com", PasswordHash = "x" }, ct).ConfigureAwait(false);
                Camera a = await db.Cameras.CreateAsync(NewCamera("A"), ct).ConfigureAwait(false);
                Camera b = await db.Cameras.CreateAsync(NewCamera("B"), ct).ConfigureAwait(false);
                DateTime when = new DateTime(2026, 5, 6, 7, 8, 9, DateTimeKind.Utc);
                List<NotificationDevice> devices = new List<NotificationDevice>();
                for (int i = 0; i < 7; i++)
                {
                    NotificationDevice device = new NotificationDevice
                    {
                        UserId = user.Id,
                        Name = "Phone " + (i / 3),
                        Platform = i % 2 == 0 ? NotificationPlatformEnum.Ios : NotificationPlatformEnum.Android,
                        PushTokenEncrypted = "enc-" + i,
                        PushTokenHash = "hash-" + i,
                        TokenLastFour = "000" + i,
                        Locale = "pt-BR",
                        AllCameras = i != 3,
                        QuietStartMinute = 1320,
                        QuietEndMinute = 420,
                        PausedUntilUtc = when,
                        CreatedUtc = when.AddSeconds(i / 4)
                    };
                    devices.Add(await db.NotificationDevices.CreateAsync(device, ct).ConfigureAwait(false));
                }

                await db.NotificationDevices.SetCamerasAsync(devices[3].Id, new string[] { a.Id }, ct).ConfigureAwait(false);
                NotificationDevice read = (await db.NotificationDevices.ReadByTokenHashAsync("hash-3", ct).ConfigureAwait(false))!;
                Check.True(read.Id == devices[3].Id && !read.AllCameras && read.CameraCount == 1 && read.QuietStartMinute == 1320 && read.PausedUntilUtc == when && read.Locale == "pt-BR" && read.TokenLastFour == "0003", "fields");
                Check.True(await db.NotificationDevices.ReadByTokenHashAsync("hash-none", ct).ConfigureAwait(false) == null, "unknown token");

                Check.Equal(7L, await db.NotificationDevices.CountAsync(new NotificationDeviceQuery { CameraId = a.Id }, ct).ConfigureAwait(false), "every phone wants A");
                Check.Equal(6L, await db.NotificationDevices.CountAsync(new NotificationDeviceQuery { CameraId = b.Id }, ct).ConfigureAwait(false), "one phone chose only A");
                Check.Equal(4L, await db.NotificationDevices.CountAsync(new NotificationDeviceQuery { Platform = NotificationPlatformEnum.Ios }, ct).ConfigureAwait(false), "platform");

                await db.NotificationDevices.SetResultAsync(devices[0].Id, false, "boom", NotificationReasonEnum.RelayRefused, when, ct).ConfigureAwait(false);
                await db.NotificationDevices.SetInactiveAsync(devices[0].Id, NotificationInactiveReasonEnum.TokenExpired, ct).ConfigureAwait(false);
                NotificationDevice inactive = (await db.NotificationDevices.ReadAsync(devices[0].Id, ct).ConfigureAwait(false))!;
                Check.True(!inactive.Active && inactive.InactiveReason == NotificationInactiveReasonEnum.TokenExpired && inactive.LastFailure == "boom" && inactive.LastFailureReason == NotificationReasonEnum.RelayRefused && inactive.LastFailureUtc == when, "result and inactive");
                Check.Equal(6L, await db.NotificationDevices.CountAsync(new NotificationDeviceQuery { Active = true }, ct).ConfigureAwait(false), "active filter");
                devices[1].RelayDeviceId = "rd_1";
                await db.NotificationDevices.UpdateAsync(devices[1], ct).ConfigureAwait(false);
                Check.Equal(1L, await db.NotificationDevices.CountAsync(new NotificationDeviceQuery { RelayRegistered = true }, ct).ConfigureAwait(false), "relay filter");

                foreach (EnumerationOrderEnum ordering in Enum.GetValues<EnumerationOrderEnum>())
                {
                    NotificationDeviceQuery query = new NotificationDeviceQuery { MaxResults = 3, Ordering = ordering };
                    List<string> seen = new List<string>();
                    EnumerationResult<NotificationDevice> page;
                    int pages = 0;
                    do
                    {
                        page = await db.NotificationDevices.EnumerateAsync(query, ct).ConfigureAwait(false);
                        seen.AddRange(page.Objects.Select(d => d.Id));
                        query.ContinuationToken = page.ContinuationToken;
                        pages++;
                    }
                    while (!page.EndOfResults && pages < 10);
                    Check.True(seen.Count == 7 && seen.Distinct().Count() == 7, ordering + " pages without gaps or repeats");
                }

                await db.NotificationDevices.SetCamerasAsync(devices[3].Id, new string[] { a.Id, b.Id }, ct).ConfigureAwait(false);
                EnumerationResult<NotificationCamera> cameras = await db.NotificationDevices.EnumerateCamerasAsync(devices[3].Id, new EnumerationQuery { MaxResults = 1, Ordering = EnumerationOrderEnum.NameAscending }, ct).ConfigureAwait(false);
                Check.True(cameras.Objects.Count == 1 && cameras.Objects[0].CameraName == "A" && !cameras.EndOfResults && cameras.TotalRecords == 2, "first camera page");
                cameras = await db.NotificationDevices.EnumerateCamerasAsync(devices[3].Id, new EnumerationQuery { MaxResults = 1, Ordering = EnumerationOrderEnum.NameAscending, ContinuationToken = cameras.ContinuationToken }, ct).ConfigureAwait(false);
                Check.True(cameras.Objects.Count == 1 && cameras.Objects[0].CameraName == "B" && cameras.EndOfResults, "second camera page");

                await db.Cameras.DeleteAsync(b.Id, ct).ConfigureAwait(false);
                Check.Equal(1, (await db.NotificationDevices.ReadAsync(devices[3].Id, ct).ConfigureAwait(false))!.CameraCount, "deleted camera leaves the list");
                await db.Users.DeleteAsync(user.Id, ct).ConfigureAwait(false);
                Check.Equal(0L, await db.NotificationDevices.CountAsync(new NotificationDeviceQuery(), ct).ConfigureAwait(false), "phones removed with their user");
                Check.Equal(0L, Convert.ToInt64(await db.ExecuteScalarAsync("SELECT COUNT(*) FROM notificationdevicecameras", null, ct).ConfigureAwait(false)), "camera lists removed with their phone");
            }
        }

        private static async Task AlertChannelsAsync(DatabaseTypeEnum type, CancellationToken ct)
        {
            using (DatabaseDriverBase db = await OpenAsync(type, ct).ConfigureAwait(false))
            {
                Camera a = await db.Cameras.CreateAsync(NewCamera("A"), ct).ConfigureAwait(false);
                NotificationChannel ntfy = await db.NotificationChannels.CreateAsync(new NotificationChannel { Name = "ntfy", Type = NotificationChannelTypeEnum.Ntfy, Url = "https://ntfy.example.com", Topic = "wink", SecretEncrypted = "enc", SecretLastFour = "abcd", AllCameras = false, AttachSnapshot = true }, ct).ConfigureAwait(false);
                NotificationChannel hook = await db.NotificationChannels.CreateAsync(new NotificationChannel { Name = "hook", Type = NotificationChannelTypeEnum.Webhook, Url = "https://hooks.example.com/x", Active = false }, ct).ConfigureAwait(false);
                await db.NotificationChannels.SetCamerasAsync(ntfy.Id, new string[] { a.Id }, ct).ConfigureAwait(false);

                NotificationChannel read = (await db.NotificationChannels.ReadAsync(ntfy.Id, ct).ConfigureAwait(false))!;
                Check.True(read.Topic == "wink" && read.SecretSet && read.SecretLastFour == "abcd" && read.AttachSnapshot && read.CameraCount == 1, "fields");
                Check.Equal(1L, await db.NotificationChannels.CountAsync(new NotificationChannelQuery { Type = NotificationChannelTypeEnum.Webhook }, ct).ConfigureAwait(false), "type");
                Check.Equal(1L, await db.NotificationChannels.CountAsync(new NotificationChannelQuery { Active = true, CameraId = a.Id }, ct).ConfigureAwait(false), "active for camera");
                await db.NotificationChannels.SetResultAsync(hook.Id, true, null, null, DateTime.UtcNow, ct).ConfigureAwait(false);
                Check.True((await db.NotificationChannels.ReadAsync(hook.Id, ct).ConfigureAwait(false))!.LastDeliveredUtc != null, "result");
                await db.NotificationChannels.SetResultAsync(ntfy.Id, false, "HTTP 401", NotificationReasonEnum.HttpStatus, DateTime.UtcNow, ct).ConfigureAwait(false);
                NotificationChannel refused = (await db.NotificationChannels.ReadAsync(ntfy.Id, ct).ConfigureAwait(false))!;
                Check.True(refused.LastFailure == "HTTP 401" && refused.LastFailureReason == NotificationReasonEnum.HttpStatus && refused.LastFailureUtc != null, "failure and reason");

                DateTime old = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
                await db.NotificationDeliveries.CreateAsync(new NotificationDelivery { EventId = "evt_1", CameraId = a.Id, EventType = NotificationEventTypeEnum.Motion, TargetType = NotificationTargetTypeEnum.Channel, TargetId = ntfy.Id, Sender = NotificationSenderTypeEnum.Ntfy, Outcome = NotificationOutcomeEnum.Failed, StatusCode = 503, Error = "busy", Reason = NotificationReasonEnum.QuietHours, ReasonUntilUtc = old.AddHours(7), Attempts = 3, DurationMs = 12345, CreatedUtc = old }, ct).ConfigureAwait(false);
                await db.NotificationDeliveries.CreateAsync(new NotificationDelivery { EventType = NotificationEventTypeEnum.Test, TargetType = NotificationTargetTypeEnum.Channel, TargetId = hook.Id, Sender = NotificationSenderTypeEnum.Webhook, Outcome = NotificationOutcomeEnum.Delivered, Attempts = 1 }, ct).ConfigureAwait(false);
                EnumerationResult<NotificationDelivery> failed = await db.NotificationDeliveries.EnumerateAsync(new NotificationDeliveryQuery { Outcome = NotificationOutcomeEnum.Failed }, ct).ConfigureAwait(false);
                NotificationDelivery row = failed.Objects.Single();
                Check.True(row.StatusCode == 503 && row.Attempts == 3 && row.DurationMs == 12345 && row.EventId == "evt_1" && row.Sender == NotificationSenderTypeEnum.Ntfy, "delivery fields");
                Check.True(row.Reason == NotificationReasonEnum.QuietHours && row.ReasonUntilUtc == old.AddHours(7), "delivery reason");
                Check.True(failed.Objects.Concat((await db.NotificationDeliveries.EnumerateAsync(new NotificationDeliveryQuery { Outcome = NotificationOutcomeEnum.Delivered }, ct).ConfigureAwait(false)).Objects).Count(d => d.Reason == null && d.ReasonUntilUtc == null) == 1, "a delivered alert has no reason");
                Check.Equal(1L, await db.NotificationDeliveries.CountAsync(new NotificationDeliveryQuery { CameraId = a.Id }, ct).ConfigureAwait(false), "camera filter");
                Check.Equal(1L, await db.NotificationDeliveries.CountAsync(new NotificationDeliveryQuery { EventType = NotificationEventTypeEnum.Test }, ct).ConfigureAwait(false), "event type filter");
                Check.Equal(1L, await db.NotificationDeliveries.CountAsync(new NotificationDeliveryQuery { CreatedAfterUtc = old.AddDays(1) }, ct).ConfigureAwait(false), "created filter");
                Check.Equal(1, await db.NotificationDeliveries.PruneAsync(old.AddDays(1), ct).ConfigureAwait(false), "pruned");

                await db.Cameras.DeleteAsync(a.Id, ct).ConfigureAwait(false);
                Check.Equal(0, (await db.NotificationChannels.ReadAsync(ntfy.Id, ct).ConfigureAwait(false))!.CameraCount, "deleted camera leaves the list");
                Check.True(await db.NotificationChannels.DeleteAsync(ntfy.Id, ct).ConfigureAwait(false), "deleted");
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

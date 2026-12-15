namespace Test.Shared
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Net.Http.Headers;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Wink.Core.Cameras;
    using Wink.Core.Database;
    using Wink.Core.Enums;
    using Wink.Core.Media;
    using Wink.Core.Models;
    using Wink.Core.Requests;
    using Wink.Core.Responses;
    using Wink.Core.Serialization;
    using Wink.Core.Settings;

    /// <summary>
    /// Real ffmpeg against a generated camera: recording, motion, live view, links, and offline detection.
    /// </summary>
    public static class CameraSuite
    {
        private const string _Id = "Camera";

        /// <summary>
        /// Build the suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Create()
        {
            return new TestSuiteDescriptor(_Id, "Cameras end to end", new TestCaseDescriptor[]
            {
                new TestCaseDescriptor(_Id, "Test", "A stream test reports the picture size, and hides the password in errors", ct => WithServerLogAsync(TestAsync, ct), new string[] { "ffmpeg" }, TestEnvironment.FfmpegSkipReason),
                new TestCaseDescriptor(_Id, "RecordAndWatch", "A moving camera is recorded, raises a described event, and plays back with byte ranges", ct => WithServerLogAsync(RecordAndWatchAsync, ct), new string[] { "ffmpeg" }, TestEnvironment.FfmpegSkipReason),
                new TestCaseDescriptor(_Id, "Burst", "Video that arrives all at once after a stall is kept in whole segments at their own times", ct => WithServerLogAsync(BurstAsync, ct), new string[] { "ffmpeg" }, TestEnvironment.FfmpegSkipReason),
                new TestCaseDescriptor(_Id, "Review", "Recorded video has a timeline, plays across segments, becomes a clip, and can be deleted", ct => WithServerLogAsync(ReviewAsync, ct), new string[] { "ffmpeg" }, TestEnvironment.FfmpegSkipReason),
                new TestCaseDescriptor(_Id, "MotionOnly", "In motion mode a still picture is discarded once motion detection is watching", ct => WithServerLogAsync(MotionOnlyAsync, ct), new string[] { "ffmpeg" }, TestEnvironment.FfmpegSkipReason),
                new TestCaseDescriptor(_Id, "MotionLeadIn", "In motion mode the video before and after motion is kept, and the rest is discarded", ct => WithServerLogAsync(MotionLeadInAsync, ct), new string[] { "ffmpeg" }, TestEnvironment.FfmpegSkipReason),
                new TestCaseDescriptor(_Id, "Follow", "Video plays before its file is finished, and the same playlist grows across finished files", ct => WithServerLogAsync(FollowAsync, ct), new string[] { "ffmpeg" }, TestEnvironment.FfmpegSkipReason),
                new TestCaseDescriptor(_Id, "LiveView", "Live view returns a playlist and segments, and links do not open other files", ct => WithServerLogAsync(LiveViewAsync, ct), new string[] { "ffmpeg" }, TestEnvironment.FfmpegSkipReason),
                new TestCaseDescriptor(_Id, "GoesOffline", "A camera that stops answering is marked offline with an event, and deleting it removes its files", ct => WithServerLogAsync(GoesOfflineAsync, ct), new string[] { "ffmpeg" }, TestEnvironment.FfmpegSkipReason)
            });
        }

        private static async Task TestAsync(CancellationToken ct)
        {
            using (FakeCamera source = new FakeCamera())
            using (ServerFixture f = await ServerFixture.StartAsync(Fast, new StubDescriber(), ct).ConfigureAwait(false))
            {
                string admin = await f.AdminAsync(ct).ConfigureAwait(false);
                StreamTestResult good = await f.JsonAsync<StreamTestResult>(HttpMethod.Post, "/api/v1/cameras/test", admin, new StreamTestRequest { Url = source.BaseUrl + "/secure.ts", Username = "viewer", Password = "p@ss/word" }, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(good.Success && good.Width == 640 && good.Height == 360 && good.VideoCodec == "h264", "good stream: " + good.Message);
                StreamTestResult bad = await f.JsonAsync<StreamTestResult>(HttpMethod.Post, "/api/v1/cameras/test", admin, new StreamTestRequest { Url = source.BaseUrl + "/secure.ts", Username = "viewer", Password = "wrong-secret" }, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(!bad.Success && !String.IsNullOrEmpty(bad.Message) && !bad.Message.Contains("wrong-secret"), "wrong password: " + bad.Message);
            }
        }

        private static async Task RecordAndWatchAsync(CancellationToken ct)
        {
            using (FakeCamera source = new FakeCamera())
            using (ServerFixture f = await ServerFixture.StartAsync(Fast, new StubDescriber(), ct).ConfigureAwait(false))
            {
                string admin = await f.AdminAsync(ct).ConfigureAwait(false);
                AiConnection connection = await f.Server.Context.Database.AiConnections.CreateAsync(new AiConnection { Name = "Stub", Provider = AiProviderEnum.Ollama }, ct).ConfigureAwait(false);
                WinkSettings settings = f.Settings.GetMasked().Settings;
                settings.Analysis.ConnectionId = connection.Id;
                await f.Settings.UpdateAsync(settings, ct).ConfigureAwait(false);
                Camera camera = await AddAsync(f, admin, source.BaseUrl + "/moving.ts", RecordingModeEnum.Continuous, ct).ConfigureAwait(false);
                EnumerationResult<Recording> recordings = await UntilAsync<Recording>(f, admin, "/api/v1/recordings?cameraId=" + camera.Id, 2, ct).ConfigureAwait(false);
                Recording recording = recordings.Objects.Last();
                Check.True(recording.SizeBytes > 1000 && recording.DurationMs > 2000 && recording.DurationMs < 10000, "recording of " + recording.DurationMs + " ms");
                EnumerationResult<CameraEvent> events = await UntilAsync<CameraEvent>(f, admin, "/api/v1/events?eventType=Motion&cameraId=" + camera.Id, 1, ct).ConfigureAwait(false);
                Check.Equal(CameraStatusEnum.Online, (await f.JsonAsync<Camera>(HttpMethod.Get, "/api/v1/cameras/" + camera.Id, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false)).Status, "status");

                MediaLink link = await f.JsonAsync<MediaLink>(HttpMethod.Post, "/api/v1/recordings/" + recording.Id + "/link", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                byte[] whole = await f.Http.GetByteArrayAsync(link.Url, ct).ConfigureAwait(false);
                Check.Equal(recording.SizeBytes, (long)whole.Length, "whole file");
                using (HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, link.Url))
                {
                    request.Headers.Range = new RangeHeaderValue(100, 199);
                    using (HttpResponseMessage response = await f.Http.SendAsync(request, ct).ConfigureAwait(false))
                    {
                        Check.Equal(HttpStatusCode.PartialContent, response.StatusCode, "range status");
                        Check.True((await response.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false)).SequenceEqual(whole.Skip(100).Take(100)), "range bytes");
                    }
                }

                CameraEvent motion = events.Objects[0];
                for (int i = 0; i < 100 && (motion.Summary == null || motion.SnapshotUrl == null); i++)
                {
                    await Task.Delay(100, ct).ConfigureAwait(false);
                    motion = await f.JsonAsync<CameraEvent>(HttpMethod.Get, "/api/v1/events/" + motion.Id, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                }

                Check.Equal(StubDescriber.Sentence, motion.Summary, "description");
                byte[] jpeg = await f.Http.GetByteArrayAsync(motion.SnapshotUrl, ct).ConfigureAwait(false);
                Check.True(jpeg.Length > 500 && jpeg[0] == 0xFF && jpeg[1] == 0xD8, "snapshot");

                await f.ExpectAsync(HttpMethod.Delete, "/api/v1/recordings/" + recording.Id, admin, null, HttpStatusCode.NoContent, ct).ConfigureAwait(false);
                await f.ExpectAsync(HttpMethod.Delete, "/v1.0/token", admin, null, HttpStatusCode.NoContent, ct).ConfigureAwait(false);
                await Task.Delay(10500, ct).ConfigureAwait(false);
                await f.ExpectAsync(HttpMethod.Get, link.Url, null, null, HttpStatusCode.Unauthorized, ct).ConfigureAwait(false);
            }
        }

        private static async Task BurstAsync(CancellationToken ct)
        {
            using (FakeCamera source = new FakeCamera())
            using (ServerFixture f = await ServerFixture.StartAsync(Fast, new StubDescriber(), ct).ConfigureAwait(false))
            {
                string admin = await f.AdminAsync(ct).ConfigureAwait(false);
                Camera camera = await AddAsync(f, admin, source.BaseUrl + "/burst.ts", RecordingModeEnum.Continuous, ct).ConfigureAwait(false);

                // The first two 5-second segments are cut within the same second. Each must be kept whole, at its own time.
                EnumerationResult<Recording> recordings = await UntilAsync<Recording>(f, admin, "/api/v1/recordings?cameraId=" + camera.Id, 3, ct).ConfigureAwait(false);
                List<Recording> sorted = recordings.Objects.OrderBy(r => r.StartUtc).ToList();
                for (int i = 0; i < sorted.Count; i++)
                {
                    if (i < sorted.Count - 1) Check.True(sorted[i].DurationMs >= 4500, "recording " + i + " has " + sorted[i].DurationMs + " ms");
                    if (i > 0) Check.True(sorted[i].StartUtc >= sorted[i - 1].EndUtc.AddMilliseconds(-500), "recording " + i + " starts before the one before it ends");
                }

                string log = f.LogTail(200);
                Check.True(!log.Contains("discarded a segment", StringComparison.Ordinal) && !log.Contains("could not store a segment", StringComparison.Ordinal), "a segment was lost");
            }
        }

        private static async Task ReviewAsync(CancellationToken ct)
        {
            using (FakeCamera source = new FakeCamera())
            using (ServerFixture f = await ServerFixture.StartAsync(Fast, new StubDescriber(), ct).ConfigureAwait(false))
            {
                string admin = await f.AdminAsync(ct).ConfigureAwait(false);
                Camera camera = await AddAsync(f, admin, source.BaseUrl + "/moving.ts", RecordingModeEnum.Continuous, ct).ConfigureAwait(false);
                string path = "/api/v1/cameras/" + camera.Id;

                // On a slow computer the simulated camera can fall behind, which leaves gaps. Wait for enough video without one.
                DateTime from = DateTime.UtcNow.AddHours(-12);
                string range = path + "/timeline?fromUtc=" + from.ToString("O") + "&toUtc=" + from.AddHours(24).ToString("O");
                TimelineResponse timeline = new TimelineResponse();
                TimeSpanRange? whole = null;
                for (int i = 0; i < 240 && whole == null; i++)
                {
                    await Task.Delay(500, ct).ConfigureAwait(false);
                    timeline = await f.JsonAsync<TimelineResponse>(HttpMethod.Get, range, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                    whole = timeline.Spans.Find(s => s.EndUtc - s.StartUtc > TimeSpan.FromSeconds(14));
                }

                Check.True(whole != null && timeline.OldestUtc == timeline.Spans[0].StartUtc && timeline.SizeBytes > 1000, "15 seconds without a gap");
                await f.ExpectAsync(HttpMethod.Get, path + "/timeline?fromUtc=2026-01-01T00:00:00Z&toUtc=2026-02-01T00:00:00Z", admin, null, HttpStatusCode.BadRequest, ct).ConfigureAwait(false);

                DateTime start = whole!.StartUtc;
                PlaybackLink playback = await f.JsonAsync<PlaybackLink>(HttpMethod.Post, path + "/playback", admin, new PlaybackRequest { FromUtc = start.AddSeconds(1) }, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(playback.Spans.Count >= 2 && playback.Spans[0].StartUtc == start && playback.Spans[0].DurationSeconds > 2, "spans");
                FfmpegResult played = await new FfmpegRunner("ffmpeg", "ffprobe", 60000).RunFfmpegCheckedAsync("play", new string[] { "-nostdin", "-v", "error", "-xerror", "-i", f.Server.BaseUrl + playback.Url, "-f", "null", "-" }, ct).ConfigureAwait(false);
                Check.Equal(String.Empty, played.StandardError.Trim(), "a player reads the playlist without errors");
                await f.ExpectAsync(HttpMethod.Post, path + "/playback", admin, new PlaybackRequest { FromUtc = start.AddDays(-3) }, HttpStatusCode.NotFound, ct).ConfigureAwait(false);

                Camera other = await f.JsonAsync<Camera>(HttpMethod.Post, "/api/v1/cameras", admin, new Camera { Name = "Other", Active = false }, HttpStatusCode.Created, ct).ConfigureAwait(false);
                Recording foreign = await f.Server.Context.Database.Recordings.CreateAsync(new Recording { CameraId = other.Id, FilePath = "x.mp4", StartUtc = start, EndUtc = start.AddSeconds(5) }, ct).ConfigureAwait(false);
                await f.ExpectAsync(HttpMethod.Get, playback.Url.Replace("index.m3u8", foreign.Id + ".mp4"), null, null, HttpStatusCode.NotFound, ct).ConfigureAwait(false);

                Clip clip = await f.JsonAsync<Clip>(HttpMethod.Post, "/api/v1/clips", admin, new ClipCreateRequest { CameraId = camera.Id, StartUtc = start.AddSeconds(2.5), EndUtc = start.AddSeconds(9), Name = "Café \"parcel\"" }, HttpStatusCode.Created, ct).ConfigureAwait(false);
                for (int i = 0; i < 100 && clip.Status == ClipStatusEnum.Processing; i++)
                {
                    await Task.Delay(100, ct).ConfigureAwait(false);
                    clip = await f.JsonAsync<Clip>(HttpMethod.Get, "/api/v1/clips/" + clip.Id, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                }

                // A busy computer receives the first seconds of the simulated stream in a burst, so the length is only roughly that of the range.
                Check.True(clip.Status == ClipStatusEnum.Ready && clip.DurationMs > 5500 && clip.DurationMs < 14000 && clip.StartUtc <= start.AddSeconds(2.5) && clip.StartUtc >= start.AddSeconds(1), clip.Status + " " + clip.DurationMs + " ms " + clip.StatusMessage);
                Check.True(clip.ExpiresUtc > DateTime.UtcNow.AddDays(29), "expiry");
                MediaLink link = await f.JsonAsync<MediaLink>(HttpMethod.Post, "/api/v1/clips/" + clip.Id + "/link", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                using (HttpResponseMessage download = await f.Http.GetAsync(link.Url + "?download=true", ct).ConfigureAwait(false))
                {
                    Check.Equal(clip.SizeBytes, download.Content.Headers.ContentLength, "download size");
                    Check.True(download.Content.Headers.ContentDisposition?.FileNameStar == "Café \"parcel\".mp4", "file name");
                }

                // A public link works without signing in, and stops when the clip is no longer shared.
                await f.ExpectAsync(HttpMethod.Post, "/api/v1/clips/" + clip.Id + "/share", null, null, HttpStatusCode.Unauthorized, ct).ConfigureAwait(false);
                Clip shared = await f.JsonAsync<Clip>(HttpMethod.Post, "/api/v1/clips/" + clip.Id + "/share", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(shared.ShareToken != null && shared.ShareToken.Length >= 32 && shared.SharedUtc != null, "shared");
                Clip again = await f.JsonAsync<Clip>(HttpMethod.Post, "/api/v1/clips/" + clip.Id + "/share", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.Equal(shared.ShareToken, again.ShareToken, "sharing again keeps the link");
                SharedClip page = await f.JsonAsync<SharedClip>(HttpMethod.Get, "/api/v1/shared/" + shared.ShareToken, null, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(page.Name == clip.Name && page.CameraName == camera.Name && page.Status == ClipStatusEnum.Ready && page.SizeBytes == clip.SizeBytes && page.VideoUrl == "/api/v1/shared/" + shared.ShareToken + "/clip.mp4", "public page");
                string shareKey = shared.ShareToken ?? String.Empty;
                string video = page.VideoUrl ?? String.Empty;
                using (HttpResponseMessage download = await f.Http.GetAsync(video + "?download=true", ct).ConfigureAwait(false))
                {
                    Check.Equal(HttpStatusCode.OK, download.StatusCode, "public download");
                    Check.Equal(clip.SizeBytes, download.Content.Headers.ContentLength, "public download size");
                    Check.True(download.Content.Headers.ContentDisposition?.FileNameStar == "Café \"parcel\".mp4", "public file name");
                }

                using (HttpRequestMessage part = new HttpRequestMessage(HttpMethod.Get, video))
                {
                    part.Headers.Range = new RangeHeaderValue(0, 99);
                    using (HttpResponseMessage partial = await f.Http.SendAsync(part, ct).ConfigureAwait(false))
                    {
                        Check.Equal(HttpStatusCode.PartialContent, partial.StatusCode, "a player can seek");
                    }
                }

                await f.ExpectAsync(HttpMethod.Get, "/api/v1/shared/" + shareKey.Substring(0, shareKey.Length - 1) + (shareKey.EndsWith('x') ? "y" : "x"), null, null, HttpStatusCode.NotFound, ct).ConfigureAwait(false);
                await f.ExpectAsync(HttpMethod.Get, "/api/v1/shared/short", null, null, HttpStatusCode.NotFound, ct).ConfigureAwait(false);
                Clip unshared = await f.JsonAsync<Clip>(HttpMethod.Delete, "/api/v1/clips/" + clip.Id + "/share", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(unshared.ShareToken == null && unshared.SharedUtc == null, "unshared");
                await f.ExpectAsync(HttpMethod.Get, "/api/v1/shared/" + shared.ShareToken, null, null, HttpStatusCode.NotFound, ct).ConfigureAwait(false);
                await f.ExpectAsync(HttpMethod.Get, video, null, null, HttpStatusCode.NotFound, ct).ConfigureAwait(false);
                Clip reshared = await f.JsonAsync<Clip>(HttpMethod.Post, "/api/v1/clips/" + clip.Id + "/share", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(reshared.ShareToken != null && reshared.ShareToken != shared.ShareToken, "sharing again makes a new link");

                await f.ExpectAsync(HttpMethod.Post, "/api/v1/clips", admin, new ClipCreateRequest { CameraId = camera.Id, StartUtc = start.AddDays(-2), EndUtc = start.AddDays(-2).AddMinutes(1) }, HttpStatusCode.BadRequest, ct).ConfigureAwait(false);
                await f.ExpectAsync(HttpMethod.Delete, "/api/v1/recordings", admin, null, HttpStatusCode.BadRequest, ct).ConfigureAwait(false);
                DeleteResult deleted = await f.JsonAsync<DeleteResult>(HttpMethod.Delete, "/api/v1/recordings?cameraId=" + camera.Id + "&toUtc=" + start.AddSeconds(9).ToString("O"), admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(deleted.DeletedCount >= 2, "deleted " + deleted.DeletedCount);
                await f.ExpectAsync(HttpMethod.Get, link.Url, null, null, HttpStatusCode.OK, ct).ConfigureAwait(false);

                await f.ExpectAsync(HttpMethod.Delete, path, admin, null, HttpStatusCode.NoContent, ct).ConfigureAwait(false);
                await f.ExpectAsync(HttpMethod.Get, "/api/v1/clips/" + clip.Id, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);

                // Pretend that the clip and the other camera's recording are old.
                DatabaseDriverBase database = f.Server.Context.Database;
                Clip old = (await database.Clips.ReadAsync(clip.Id, ct).ConfigureAwait(false))!;
                await database.Clips.DeleteAsync(old.Id, ct).ConfigureAwait(false);
                old.CreatedUtc = DateTime.UtcNow.AddDays(-31);
                await database.Clips.CreateAsync(old, ct).ConfigureAwait(false);
                await database.Recordings.DeleteAsync(foreign.Id, ct).ConfigureAwait(false);
                foreign.StartUtc = DateTime.UtcNow.AddHours(-170);
                foreign.EndUtc = foreign.StartUtc.AddMinutes(1);
                await database.Recordings.CreateAsync(foreign, ct).ConfigureAwait(false);
                Check.Equal(2, await f.Server.Context.Retention.RunAsync(ct).ConfigureAwait(false), "expired");
                await f.ExpectAsync(HttpMethod.Get, "/api/v1/clips/" + clip.Id, admin, null, HttpStatusCode.NotFound, ct).ConfigureAwait(false);
                await f.ExpectAsync(HttpMethod.Get, link.Url, null, null, HttpStatusCode.NotFound, ct).ConfigureAwait(false);
                await f.ExpectAsync(HttpMethod.Get, "/api/v1/shared/" + reshared.ShareToken, null, null, HttpStatusCode.NotFound, ct).ConfigureAwait(false);
            }
        }

        private static async Task MotionOnlyAsync(CancellationToken ct)
        {
            using (FakeCamera source = new FakeCamera())
            using (ServerFixture f = await ServerFixture.StartAsync(Fast, new StubDescriber(), ct).ConfigureAwait(false))
            {
                string admin = await f.AdminAsync(ct).ConfigureAwait(false);
                Camera still = await AddAsync(f, admin, source.BaseUrl + "/still.ts", RecordingModeEnum.Motion, ct).ConfigureAwait(false);
                Camera moving = await AddAsync(f, admin, source.BaseUrl + "/moving.ts", RecordingModeEnum.Motion, ct).ConfigureAwait(false);
                EnumerationResult<Recording> recordings = await UntilAsync<Recording>(f, admin, "/api/v1/recordings?cameraId=" + moving.Id, 4, ct).ConfigureAwait(false);

                // On a busy computer motion detection can start after the first segment ends; that segment is kept unmarked.
                EnumerationResult<CameraEvent> motion = await f.JsonAsync<EnumerationResult<CameraEvent>>(HttpMethod.Get, "/api/v1/events?eventType=Motion&cameraId=" + moving.Id, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(motion.Objects.Count > 0, "motion on the moving camera");
                DateTime watching = motion.Objects.Min(e => e.StartUtc);
                List<Recording> afterwards = recordings.Objects.Where(r => r.EndUtc > watching).ToList();
                Check.True(afterwards.Count >= 2 && afterwards.TrueForAll(r => r.HasMotion), "marked as motion: " + afterwards.Count(r => r.HasMotion) + " of " + afterwards.Count + " after " + watching.ToString("HH:mm:ss.fff") + ": "
                    + String.Join(", ", afterwards.Select(r => r.StartUtc.ToString("HH:mm:ss.fff") + "-" + r.EndUtc.ToString("HH:mm:ss.fff") + (r.HasMotion ? " motion" : " still"))));
                EnumerationResult<Recording> none = new EnumerationResult<Recording> { TotalRecords = 99 };
                // Recording and motion detection both read the first seconds of a stream before they start, then go through them
                // at once. The first two segments can therefore start a moment before motion detection is watching, and are then
                // kept. A later segment waits two seconds before it goes.
                for (int i = 0; i < 40 && none.TotalRecords > 2; i++)
                {
                    await Task.Delay(100, ct).ConfigureAwait(false);
                    none = await f.JsonAsync<EnumerationResult<Recording>>(HttpMethod.Get, "/api/v1/recordings?cameraId=" + still.Id, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                }

                EnumerationResult<CameraEvent> quiet = await f.JsonAsync<EnumerationResult<CameraEvent>>(HttpMethod.Get, "/api/v1/events?eventType=Motion&cameraId=" + still.Id, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(none.TotalRecords <= 2 && quiet.TotalRecords == 0, "still camera has " + none.TotalRecords + " recordings and " + quiet.TotalRecords + " events");
            }
        }

        private static async Task MotionLeadInAsync(CancellationToken ct)
        {
            using (FakeCamera source = new FakeCamera())
            using (ServerFixture f = await ServerFixture.StartAsync(s =>
            {
                Fast(s);
                s.Recording.MotionPaddingSeconds = 10;
            }, new StubDescriber(), ct).ConfigureAwait(false))
            {
                string admin = await f.AdminAsync(ct).ConfigureAwait(false);
                Camera camera = await AddAsync(f, admin, source.BaseUrl + "/still.ts", RecordingModeEnum.Motion, ct).ConfigureAwait(false);
                DatabaseDriverBase database = f.Server.Context.Database;

                // Three still files are there, or are waiting to be discarded, when the motion starts.
                await UntilAsync<Recording>(f, admin, "/api/v1/recordings?cameraId=" + camera.Id, 3, ct).ConfigureAwait(false);
                DateTime motion = DateTime.UtcNow;
                await database.Events.CreateAsync(new CameraEvent { CameraId = camera.Id, EventType = CameraEventTypeEnum.Motion, StartUtc = motion, EndUtc = motion.AddSeconds(1), Message = "Motion" }, ct).ConfigureAwait(false);
                await Task.Delay(TimeSpan.FromSeconds(40), ct).ConfigureAwait(false);

                List<Recording> around = await database.Recordings.ReadRangeAsync(camera.Id, motion.AddSeconds(-10), motion.AddSeconds(10), 100, ct).ConfigureAwait(false);
                Check.True(around.Count >= 4 && around[0].StartUtc <= motion.AddSeconds(-9) && around[around.Count - 1].EndUtc >= motion.AddSeconds(9), "10 seconds before and after, in " + around.Count + " files");
                for (int i = 1; i < around.Count; i++) Check.True((around[i].StartUtc - around[i - 1].EndUtc).Duration() < TimeSpan.FromSeconds(1.5), "no gap before file " + i);
                List<Recording> later = await database.Recordings.ReadRangeAsync(camera.Id, motion.AddSeconds(17), motion.AddSeconds(21), 100, ct).ConfigureAwait(false);
                Check.Equal(0, later.Count, "still files after the motion");
            }
        }

        private static async Task FollowAsync(CancellationToken ct)
        {
            using (FakeCamera source = new FakeCamera())
            using (ServerFixture f = await ServerFixture.StartAsync(s =>
            {
                Fast(s);
                s.Recording.SegmentSeconds = 12;
            }, new StubDescriber(), ct).ConfigureAwait(false))
            {
                string admin = await f.AdminAsync(ct).ConfigureAwait(false);
                Camera camera = await AddAsync(f, admin, source.BaseUrl + "/moving.ts", RecordingModeEnum.Continuous, ct).ConfigureAwait(false);
                string path = "/api/v1/cameras/" + camera.Id + "/playback";
                DateTime from = DateTime.UtcNow.AddSeconds(-5);
                DateTime to = DateTime.UtcNow.AddSeconds(35);
                PlaybackLink? link = null;
                for (int i = 0; i < 100 && link == null; i++)
                {
                    await Task.Delay(200, ct).ConfigureAwait(false);
                    using (HttpResponseMessage answer = await f.SendAsync(HttpMethod.Post, path, admin, new PlaybackRequest { FromUtc = from, ToUtc = to, Follow = true }, ct).ConfigureAwait(false))
                    {
                        if (answer.StatusCode == HttpStatusCode.OK) link = WinkSerializer.Deserialize<PlaybackLink>(await answer.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
                    }
                }

                Check.True(link != null && link.Growing && link.Spans.Count == 1 && link.Spans[0].DurationSeconds > 0.5 && link.Spans[0].DurationSeconds < 11, "video before the first file is finished");
                EnumerationResult<Recording> finished = await f.JsonAsync<EnumerationResult<Recording>>(HttpMethod.Get, "/api/v1/recordings?cameraId=" + camera.Id, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.Equal(0L, finished.TotalRecords, "finished files");

                // Every answer must be the one before it with more at the end, also when files finish in between.
                string previous = await f.ExpectAsync(HttpMethod.Get, link!.Url, null, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(previous.Contains("#EXT-X-PLAYLIST-TYPE:EVENT", StringComparison.Ordinal) && !previous.Contains("#EXT-X-ENDLIST", StringComparison.Ordinal), "open playlist");
                for (int i = 0; i < 80 && !previous.Contains("#EXT-X-ENDLIST", StringComparison.Ordinal); i++)
                {
                    await Task.Delay(1000, ct).ConfigureAwait(false);
                    string next = await f.ExpectAsync(HttpMethod.Get, link.Url, null, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                    Check.True(next.StartsWith(previous, StringComparison.Ordinal), "the playlist changed instead of growing:\n" + previous + "\n---\n" + next);
                    previous = next;
                }

                Check.True(previous.EndsWith("#EXT-X-ENDLIST\n", StringComparison.Ordinal), "the playlist ends");
                Check.True(previous.Split("#EXT-X-MAP").Length - 1 >= 3, "several files");
                FfmpegResult played = await new FfmpegRunner("ffmpeg", "ffprobe", 60000).RunFfmpegCheckedAsync("play", new string[] { "-nostdin", "-v", "error", "-xerror", "-i", f.Server.BaseUrl + link.Url, "-f", "null", "-" }, ct).ConfigureAwait(false);
                Check.Equal(String.Empty, played.StandardError.Trim(), "a player reads the playlist without errors");

                // Somebody who starts now gets the finished files, and cannot open the files kept for the other player.
                string part = previous.Split('\n').First(l => l.StartsWith("open-", StringComparison.Ordinal));
                PlaybackLink late = await f.JsonAsync<PlaybackLink>(HttpMethod.Post, path, admin, new PlaybackRequest { FromUtc = from, ToUtc = from.AddSeconds(12) }, HttpStatusCode.OK, ct).ConfigureAwait(false);
                string closed = await f.ExpectAsync(HttpMethod.Get, late.Url, null, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(!late.Growing && closed.Contains("#EXT-X-PLAYLIST-TYPE:VOD", StringComparison.Ordinal) && !closed.Contains("open-", StringComparison.Ordinal), "finished files for a new player");
                await f.ExpectAsync(HttpMethod.Get, link.Url.Replace("index.m3u8", part), null, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                await f.ExpectAsync(HttpMethod.Get, late.Url.Replace("index.m3u8", part), null, null, HttpStatusCode.NotFound, ct).ConfigureAwait(false);

                // Deleting the video also deletes the files kept for players.
                await f.JsonAsync<DeleteResult>(HttpMethod.Delete, "/api/v1/recordings?cameraId=" + camera.Id + "&toUtc=" + to.ToString("O"), admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                await f.ExpectAsync(HttpMethod.Get, link.Url.Replace("index.m3u8", part), null, null, HttpStatusCode.NotFound, ct).ConfigureAwait(false);
            }
        }

        private static async Task LiveViewAsync(CancellationToken ct)
        {
            using (FakeCamera source = new FakeCamera())
            using (ServerFixture f = await ServerFixture.StartAsync(Fast, new StubDescriber(), ct).ConfigureAwait(false))
            {
                string admin = await f.AdminAsync(ct).ConfigureAwait(false);
                Camera camera = await AddAsync(f, admin, source.BaseUrl + "/moving.ts", RecordingModeEnum.Off, ct).ConfigureAwait(false);
                MediaLink link = await f.JsonAsync<MediaLink>(HttpMethod.Post, "/api/v1/cameras/" + camera.Id + "/live", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                string playlist = await f.ExpectAsync(HttpMethod.Get, link.Url, null, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(playlist.StartsWith("#EXTM3U", StringComparison.Ordinal), "playlist");
                string segment = playlist.Split('\n').First(l => l.Length > 0 && l[0] != '#').Trim();
                string folder = link.Url.Substring(0, link.Url.LastIndexOf('/') + 1);
                Check.True((await f.Http.GetByteArrayAsync(folder + segment, ct).ConfigureAwait(false)).Length > 1000, "segment");
                await f.ExpectAsync(HttpMethod.Get, folder + "..%2F..%2Fwink.db", null, null, HttpStatusCode.NotFound, ct).ConfigureAwait(false);
                await f.ExpectAsync(HttpMethod.Get, link.Url.Replace("/live/index.m3u8", "/recording.mp4"), null, null, HttpStatusCode.Unauthorized, ct).ConfigureAwait(false);
                using (HttpResponseMessage picture = await f.SendAsync(HttpMethod.Get, "/api/v1/cameras/" + camera.Id + "/snapshot", admin, null, ct).ConfigureAwait(false))
                {
                    string type = picture.Content.Headers.ContentType?.MediaType ?? "";
                    string detail = type == "image/jpeg" ? "" : (int)picture.StatusCode + " " + await picture.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                    Check.True(type == "image/jpeg", "snapshot was '" + type + "': " + detail);
                }
            }
        }

        private static async Task GoesOfflineAsync(CancellationToken ct)
        {
            using (FakeCamera source = new FakeCamera())
            using (ServerFixture f = await ServerFixture.StartAsync(Fast, new StubDescriber(), ct).ConfigureAwait(false))
            {
                string admin = await f.AdminAsync(ct).ConfigureAwait(false);
                Camera camera = await AddAsync(f, admin, source.BaseUrl + "/moving.ts", RecordingModeEnum.Continuous, ct).ConfigureAwait(false);
                EnumerationResult<Recording> recordings = await UntilAsync<Recording>(f, admin, "/api/v1/recordings?cameraId=" + camera.Id, 1, ct).ConfigureAwait(false);
                source.Dispose();
                await UntilAsync<CameraEvent>(f, admin, "/api/v1/events?eventType=CameraOffline&cameraId=" + camera.Id, 1, ct).ConfigureAwait(false);
                Check.Equal(CameraStatusEnum.Offline, (await f.JsonAsync<Camera>(HttpMethod.Get, "/api/v1/cameras/" + camera.Id, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false)).Status, "status");
                MediaStorage storage = f.Server.Context.Cameras.Storage;
                string file = storage.Resolve((await f.Server.Context.Database.Recordings.ReadAsync(recordings.Objects[0].Id, ct).ConfigureAwait(false))!.FilePath!);
                Check.True(System.IO.File.Exists(file), "file before");
                await f.ExpectAsync(HttpMethod.Delete, "/api/v1/cameras/" + camera.Id, admin, null, HttpStatusCode.NoContent, ct).ConfigureAwait(false);
                Check.True(!System.IO.File.Exists(file), "file after");
            }
        }

        private static async Task WithServerLogAsync(Func<CancellationToken, Task> test, CancellationToken ct)
        {
            using (ThreadPoolProbe probe = new ThreadPoolProbe())
            {
                try
                {
                    await test(ct).ConfigureAwait(false);
                }
                catch (Exception ex) when (!(ex is OperationCanceledException))
                {
                    throw new InvalidOperationException(ex.Message + "\n" + probe.Describe() + "\nServer log:\n" + ServerFixture.LastLogTail(), ex);
                }
            }
        }

        private static void Fast(WinkSettings settings)
        {
            settings.Recording.SegmentSeconds = 5;
            settings.Recording.MotionPaddingSeconds = 0;
            settings.Motion.CooldownSeconds = 2;
            settings.LiveView.SegmentSeconds = 1;
            settings.Analysis.Enable = true;
        }

        private static Task<Camera> AddAsync(ServerFixture f, string admin, string url, RecordingModeEnum mode, CancellationToken ct)
        {
            // The moving test picture changes 4% to 8% of the frame, around the 5% of the default sensitivity, like a small
            // object far away. Sensitivity 80 (1.3%) sees all of it.
            return f.JsonAsync<Camera>(HttpMethod.Post, "/api/v1/cameras", admin, new Camera { Name = "Test " + mode, MainStreamUrl = url, RecordingMode = mode, AnalysisEnabled = true, MotionSensitivity = 80 }, HttpStatusCode.Created, ct);
        }

        private static async Task<EnumerationResult<T>> UntilAsync<T>(ServerFixture f, string token, string path, int count, CancellationToken ct) where T : class
        {
            DateTime deadline = DateTime.UtcNow.AddSeconds(45);
            EnumerationResult<T> result;
            do
            {
                await Task.Delay(250, ct).ConfigureAwait(false);
                result = await f.JsonAsync<EnumerationResult<T>>(HttpMethod.Get, path, token, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
            }
            while (result.Objects.Count < count && DateTime.UtcNow < deadline);

            if (result.Objects.Count < count) Check.True(false, path + " returned " + result.Objects.Count + " of " + count + " within 45 seconds");
            return result;
        }
    }
}

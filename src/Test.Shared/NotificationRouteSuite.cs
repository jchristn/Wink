namespace Test.Shared
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Wink.Core.Enums;
    using Wink.Core.Models;
    using Wink.Core.Notifications;
    using Wink.Core.Requests;
    using Wink.Core.Responses;
    using Wink.Core.Settings;

    /// <summary>
    /// The alert routes: phones, channels, deliveries, the relay, settings, and request history redaction.
    /// </summary>
    public static class NotificationRouteSuite
    {
        private const string _Id = "NotificationRoutes";
        private const string _Devices = "/api/v1/notifications/devices";
        private const string _Channels = "/api/v1/notifications/channels";
        private const string _Deliveries = "/api/v1/notifications/deliveries";
        private const string _Relay = "/api/v1/notifications/relay";
        private const string _HookSecret = "hook-signing-secret-5678";

        /// <summary>
        /// Build the suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Create()
        {
            return new TestSuiteDescriptor(_Id, "Alert routes", new TestCaseDescriptor[]
            {
                new TestCaseDescriptor(_Id, "Register", "A phone registers by push token, moves to a new user, and never returns its token", RegisterAsync),
                new TestCaseDescriptor(_Id, "Devices", "Phones are listed with filters, changed, given cameras, and removed", DevicesAsync),
                new TestCaseDescriptor(_Id, "Channels", "Channels keep their secret hidden, keep it when left out, and need it again for a new ntfy server", ChannelsAsync),
                new TestCaseDescriptor(_Id, "Deliveries", "A test alert reaches a signed webhook and is listed with names and filters", DeliveriesAsync),
                new TestCaseDescriptor(_Id, "Relay", "The relay status comes from the settings, registering needs the relay on, and leaving without keys is harmless", RelayAsync),
                new TestCaseDescriptor(_Id, "Settings", "The Notifications block can be changed, and the relay secret is masked", SettingsAsync),
                new TestCaseDescriptor(_Id, "Redaction", "Request history keeps no push token or channel secret", RedactionAsync),
                new TestCaseDescriptor(_Id, "CameraHook", "A camera event reaches a webhook through the camera host", CameraHookAsync)
            });
        }

        private static async Task RegisterAsync(CancellationToken ct)
        {
            ServerFixture f = await ServerFixture.SharedAsync(ct).ConfigureAwait(false);
            string admin = await f.AdminAsync(ct).ConfigureAwait(false);
            string token = Token();

            string text = await f.ExpectAsync(HttpMethod.Post, _Devices + "/register", admin, Register(token, "Pixel", "pt-BR"), HttpStatusCode.Created, ct).ConfigureAwait(false);
            Check.True(!text.Contains(token) && !text.Contains("PushToken") && !text.Contains("RelayDeviceId"), "token not returned");
            NotificationDevice device = ReadDevice(text);
            Check.True(device.Id.StartsWith("ntd_", StringComparison.Ordinal) && device.AllCameras && device.MotionAlerts && device.OfflineAlerts && device.Active, "defaults");
            Check.True(device.TokenLastFour != null && token.Contains(device.TokenLastFour + "]"), "last four");
            Check.True(device.UserName != null && !device.RelayRegistered, "user name and relay");
            Check.Equal("pt-BR", device.Locale, "locale");

            TestUser other = await AddUserAsync(f, admin, ct).ConfigureAwait(false);
            NotificationDevice again = await f.JsonAsync<NotificationDevice>(HttpMethod.Post, _Devices + "/register", other.Token, Register(token, "Pixel 9", "en"), HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.True(again.Id == device.Id && again.UserId == other.Id && again.Name == "Pixel 9" && again.Locale == "en", "the same phone moves to the new user");

            await f.ExpectAsync(HttpMethod.Post, _Devices + "/register", admin, Register("not-a-token", "x", null), HttpStatusCode.BadRequest, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Post, _Devices + "/register", admin, Register(Token(), "x", "not a locale!"), HttpStatusCode.BadRequest, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Post, _Devices + "/register", null, Register(Token(), "x", null), HttpStatusCode.Unauthorized, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Delete, _Devices + "/" + device.Id, other.Token, null, HttpStatusCode.NoContent, ct).ConfigureAwait(false);
        }

        private static async Task DevicesAsync(CancellationToken ct)
        {
            ServerFixture f = await ServerFixture.SharedAsync(ct).ConfigureAwait(false);
            string admin = await f.AdminAsync(ct).ConfigureAwait(false);
            Camera camera = await f.JsonAsync<Camera>(HttpMethod.Post, "/api/v1/cameras", admin, new Camera { Name = "Alerts camera", Hostname = "127.0.0.1", Active = false }, HttpStatusCode.Created, ct).ConfigureAwait(false);

            NotificationDeviceRegisterRequest android = Register(Token(), "Android phone", "de");
            android.Platform = NotificationPlatformEnum.Android;
            NotificationDevice phone = await f.JsonAsync<NotificationDevice>(HttpMethod.Post, _Devices + "/register", admin, android, HttpStatusCode.Created, ct).ConfigureAwait(false);

            EnumerationResult<NotificationDevice> androids = await f.JsonAsync<EnumerationResult<NotificationDevice>>(HttpMethod.Get, _Devices + "?platform=Android&active=true&maxResults=1000", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.True(androids.Objects.Any(d => d.Id == phone.Id) && androids.Objects.All(d => d.Platform == NotificationPlatformEnum.Android), "platform filter");
            EnumerationResult<NotificationDevice> ios = await f.JsonAsync<EnumerationResult<NotificationDevice>>(HttpMethod.Post, _Devices + "/enumerate", admin, new NotificationDeviceQuery { Platform = NotificationPlatformEnum.Ios, MaxResults = 1000 }, HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.True(ios.Objects.All(d => d.Id != phone.Id), "enumerate filter");
            await f.ExpectAsync(HttpMethod.Get, _Devices + "?platform=Windows", admin, null, HttpStatusCode.BadRequest, ct).ConfigureAwait(false);

            NotificationDeviceUpdateRequest update = new NotificationDeviceUpdateRequest
            {
                Name = "Kitchen phone",
                AllCameras = false,
                CameraIds = new List<string> { camera.Id },
                MotionAlerts = true,
                OfflineAlerts = false,
                QuietStartMinute = 1320,
                QuietEndMinute = 420,
                PausedUntilUtc = null
            };
            NotificationDevice changed = await f.JsonAsync<NotificationDevice>(HttpMethod.Put, _Devices + "/" + phone.Id, admin, update, HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.True(changed.Name == "Kitchen phone" && !changed.AllCameras && changed.CameraCount == 1 && !changed.OfflineAlerts && changed.QuietStartMinute == 1320, "changed");
            Check.Equal("de", changed.Locale, "locale kept when left out");

            EnumerationResult<NotificationCamera> cameras = await f.JsonAsync<EnumerationResult<NotificationCamera>>(HttpMethod.Get, _Devices + "/" + phone.Id + "/cameras", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.True(cameras.Objects.Count == 1 && cameras.Objects[0].CameraId == camera.Id && cameras.Objects[0].CameraName == "Alerts camera", "camera list");
            EnumerationResult<NotificationCamera> posted = await f.JsonAsync<EnumerationResult<NotificationCamera>>(HttpMethod.Post, _Devices + "/" + phone.Id + "/cameras/enumerate", admin, new EnumerationQuery(), HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.Equal(1, posted.Objects.Count, "camera list by POST");
            EnumerationResult<NotificationDevice> forCamera = await f.JsonAsync<EnumerationResult<NotificationDevice>>(HttpMethod.Get, _Devices + "?cameraId=" + camera.Id + "&maxResults=1000", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.True(forCamera.Objects.Any(d => d.Id == phone.Id), "camera filter");

            update.CameraIds = null;
            update.Name = "Kitchen";
            string noList = await f.ExpectAsync(HttpMethod.Put, _Devices + "/" + phone.Id, admin, update, HttpStatusCode.BadRequest, ct).ConfigureAwait(false);
            Check.True(noList.Contains("at least one camera"), "chosen cameras without a list are refused: " + noList);
            update.CameraIds = new List<string>();
            string emptyList = await f.ExpectAsync(HttpMethod.Put, _Devices + "/" + phone.Id, admin, update, HttpStatusCode.BadRequest, ct).ConfigureAwait(false);
            Check.True(emptyList.Contains("at least one camera"), "an empty camera list is refused");
            update.CameraIds = new List<string> { " " };
            await f.ExpectAsync(HttpMethod.Put, _Devices + "/" + phone.Id, admin, update, HttpStatusCode.BadRequest, ct).ConfigureAwait(false);
            Check.Equal(1, (await f.JsonAsync<NotificationDevice>(HttpMethod.Get, _Devices + "/" + phone.Id, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false)).CameraCount, "a refused change keeps the list");

            update.CameraIds = null;
            update.AllCameras = true;
            NotificationDevice kept = await f.JsonAsync<NotificationDevice>(HttpMethod.Put, _Devices + "/" + phone.Id, admin, update, HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.True(kept.AllCameras && kept.CameraCount == 1, "list kept when left out with every camera");
            update.AllCameras = false;
            update.CameraIds = new List<string> { camera.Id };

            string raw = "{\"Name\":\"Kitchen\",\"AllCameras\":true,\"MotionAlerts\":true,\"OfflineAlerts\":true,\"QuietStartMinute\":null,\"QuietEndMinute\":null,\"PausedUntilUtc\":null,\"Locale\":null}";
            NotificationDevice cleared = await f.JsonAsync<NotificationDevice>(HttpMethod.Put, _Devices + "/" + phone.Id, admin, raw, HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.True(cleared.Locale == null && cleared.QuietStartMinute == null, "explicit null clears the locale");

            update.QuietEndMinute = null;
            update.QuietStartMinute = 60;
            await f.ExpectAsync(HttpMethod.Put, _Devices + "/" + phone.Id, admin, update, HttpStatusCode.BadRequest, ct).ConfigureAwait(false);
            update.QuietEndMinute = 1440;
            await f.ExpectAsync(HttpMethod.Put, _Devices + "/" + phone.Id, admin, update, HttpStatusCode.BadRequest, ct).ConfigureAwait(false);
            update.QuietStartMinute = null;
            update.QuietEndMinute = null;
            await f.ExpectAsync(HttpMethod.Put, _Devices + "/" + phone.Id, admin, update, HttpStatusCode.OK, ct).ConfigureAwait(false);
            update.CameraIds = new List<string> { "cam_missing" };
            await f.ExpectAsync(HttpMethod.Put, _Devices + "/" + phone.Id, admin, update, HttpStatusCode.BadRequest, ct).ConfigureAwait(false);

            await f.ExpectAsync(HttpMethod.Delete, "/api/v1/cameras/" + camera.Id, admin, null, HttpStatusCode.NoContent, ct).ConfigureAwait(false);
            NotificationDevice afterCamera = await f.JsonAsync<NotificationDevice>(HttpMethod.Get, _Devices + "/" + phone.Id, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.Equal(0, afterCamera.CameraCount, "deleting the camera removes it from the list");

            await f.ExpectAsync(HttpMethod.Delete, _Devices + "/" + phone.Id, admin, null, HttpStatusCode.NoContent, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Get, _Devices + "/" + phone.Id, admin, null, HttpStatusCode.NotFound, ct).ConfigureAwait(false);
        }

        private static async Task ChannelsAsync(CancellationToken ct)
        {
            ServerFixture f = await ServerFixture.SharedAsync(ct).ConfigureAwait(false);
            string admin = await f.AdminAsync(ct).ConfigureAwait(false);

            NotificationChannelSaveRequest save = Ntfy("https://ntfy.example.com", "tk_secret_token_abcd");
            string text = await f.ExpectAsync(HttpMethod.Post, _Channels, admin, save, HttpStatusCode.Created, ct).ConfigureAwait(false);
            Check.True(!text.Contains("tk_secret_token_abcd") && !text.Contains("SecretEncrypted"), "secret not returned");
            NotificationChannel channel = ReadChannel(text);
            Check.True(channel.Id.StartsWith("nch_", StringComparison.Ordinal) && SecretSet(text) && channel.SecretLastFour == "abcd", "secret set");

            NotificationChannelSaveRequest keep = Ntfy("https://ntfy.example.com", null);
            keep.Name = "renamed";
            string keptText = await f.ExpectAsync(HttpMethod.Put, _Channels + "/" + channel.Id, admin, keep, HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.True(SecretSet(keptText) && ReadChannel(keptText).Name == "renamed" && ReadChannel(keptText).SecretLastFour == "abcd", "secret kept when left out");

            NotificationChannelSaveRequest moved = Ntfy("https://other.example.com", null);
            string refused = await f.ExpectAsync(HttpMethod.Put, _Channels + "/" + channel.Id, admin, moved, HttpStatusCode.BadRequest, ct).ConfigureAwait(false);
            Check.True(refused.Contains("access token again"), "token needed for a new server");

            string removeSecret = "{\"Name\":\"renamed\",\"Type\":\"Ntfy\",\"Url\":\"https://other.example.com\",\"Topic\":\"wink\",\"Secret\":null,\"AllCameras\":true,\"MotionAlerts\":true,\"OfflineAlerts\":true,\"AttachSnapshot\":true,\"Active\":true}";
            string removedText = await f.ExpectAsync(HttpMethod.Put, _Channels + "/" + channel.Id, admin, removeSecret, HttpStatusCode.OK, ct).ConfigureAwait(false);
            NotificationChannel removed = ReadChannel(removedText);
            Check.True(!SecretSet(removedText) && removed.SecretLastFour == null && removed.AttachSnapshot, "null removes the secret");

            EnumerationResult<NotificationChannel> ntfy = await f.JsonAsync<EnumerationResult<NotificationChannel>>(HttpMethod.Get, _Channels + "?type=Ntfy&maxResults=1000", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.True(ntfy.Objects.Any(c => c.Id == channel.Id) && ntfy.Objects.All(c => c.Type == NotificationChannelTypeEnum.Ntfy), "type filter");
            EnumerationResult<NotificationChannel> hooks = await f.JsonAsync<EnumerationResult<NotificationChannel>>(HttpMethod.Post, _Channels + "/enumerate", admin, new NotificationChannelQuery { Type = NotificationChannelTypeEnum.Webhook }, HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.True(hooks.Objects.All(c => c.Id != channel.Id), "enumerate filter");
            EnumerationResult<NotificationCamera> cameras = await f.JsonAsync<EnumerationResult<NotificationCamera>>(HttpMethod.Get, _Channels + "/" + channel.Id + "/cameras", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.Equal(0, cameras.Objects.Count, "no cameras chosen");

            foreach (string url in new string[] { "ftp://ntfy.example.com", "https://me:pw@ntfy.example.com", "ntfy.example.com", String.Empty })
            {
                await f.ExpectAsync(HttpMethod.Post, _Channels, admin, Ntfy(url, null), HttpStatusCode.BadRequest, ct).ConfigureAwait(false);
            }

            NotificationChannelSaveRequest chosen = Ntfy("https://ntfy.example.com", null);
            chosen.AllCameras = false;
            string noCameras = await f.ExpectAsync(HttpMethod.Post, _Channels, admin, chosen, HttpStatusCode.BadRequest, ct).ConfigureAwait(false);
            Check.True(noCameras.Contains("at least one camera"), "a new channel with chosen cameras and no list is refused: " + noCameras);
            chosen.CameraIds = new List<string>();
            await f.ExpectAsync(HttpMethod.Post, _Channels, admin, chosen, HttpStatusCode.BadRequest, ct).ConfigureAwait(false);
            string emptyUpdate = await f.ExpectAsync(HttpMethod.Put, _Channels + "/" + channel.Id, admin, chosen, HttpStatusCode.BadRequest, ct).ConfigureAwait(false);
            Check.True(emptyUpdate.Contains("at least one camera"), "a channel changed to no cameras is refused");
            chosen.CameraIds = null;
            await f.ExpectAsync(HttpMethod.Put, _Channels + "/" + channel.Id, admin, chosen, HttpStatusCode.BadRequest, ct).ConfigureAwait(false);
            Check.True((await f.JsonAsync<NotificationChannel>(HttpMethod.Get, _Channels + "/" + channel.Id, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false)).AllCameras, "a refused change keeps every camera");

            NotificationChannelSaveRequest open = new NotificationChannelSaveRequest { Name = "Unsigned hook", Type = NotificationChannelTypeEnum.Webhook, Url = "https://hooks.example.com/open", AllCameras = true, MotionAlerts = true, OfflineAlerts = true, Active = false };
            string openText = await f.ExpectAsync(HttpMethod.Post, _Channels, admin, open, HttpStatusCode.Created, ct).ConfigureAwait(false);
            Check.True(!SecretSet(openText), "a webhook without a secret is allowed");
            await f.ExpectAsync(HttpMethod.Delete, _Channels + "/" + ReadChannel(openText).Id, admin, null, HttpStatusCode.NoContent, ct).ConfigureAwait(false);

            NotificationChannelSaveRequest badTopic = Ntfy("https://ntfy.example.com", null);
            badTopic.Topic = "has spaces/and slashes";
            await f.ExpectAsync(HttpMethod.Post, _Channels, admin, badTopic, HttpStatusCode.BadRequest, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Delete, _Channels + "/" + channel.Id, admin, null, HttpStatusCode.NoContent, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Get, _Channels + "/" + channel.Id, admin, null, HttpStatusCode.NotFound, ct).ConfigureAwait(false);
        }

        private static async Task DeliveriesAsync(CancellationToken ct)
        {
            using (FakeWebhook hook = new FakeWebhook())
            using (ServerFixture f = await ServerFixture.StartAsync(s => s.Notifications.PublicUrl = "https://wink.example.com", null, ct).ConfigureAwait(false))
            {
                string admin = await f.AdminAsync(ct).ConfigureAwait(false);
                f.Server.Context.Notifications.RetryDelays = new List<TimeSpan> { TimeSpan.FromMilliseconds(5) };
                NotificationChannelSaveRequest save = new NotificationChannelSaveRequest { Name = "Home hook", Type = NotificationChannelTypeEnum.Webhook, Url = hook.BaseUrl + "/wink", Secret = _HookSecret, AllCameras = true, MotionAlerts = true, OfflineAlerts = true, Active = true };
                NotificationChannel channel = await f.JsonAsync<NotificationChannel>(HttpMethod.Post, _Channels, admin, save, HttpStatusCode.Created, ct).ConfigureAwait(false);

                DateTime before = DateTime.UtcNow.AddSeconds(-1);
                NotificationDelivery delivery = await f.JsonAsync<NotificationDelivery>(HttpMethod.Post, _Channels + "/" + channel.Id + "/test", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(delivery.Outcome == NotificationOutcomeEnum.Delivered && delivery.Sender == NotificationSenderTypeEnum.Webhook && delivery.EventType == NotificationEventTypeEnum.Test && delivery.StatusCode == 200, "delivered");
                FakeRequest request = hook.Requests.Single();
                Check.True(FakeWebhook.Verify(request, _HookSecret), "signed");
                using (JsonDocument json = JsonDocument.Parse(request.Text))
                {
                    Check.Equal("Test", json.RootElement.GetProperty("EventType").GetString(), "event type");
                    Check.Equal("https://wink.example.com/dashboard/events", json.RootElement.GetProperty("DashboardUrl").GetString(), "link to the dashboard");
                }

                hook.Answer(400);
                NotificationDelivery failed = await f.JsonAsync<NotificationDelivery>(HttpMethod.Post, _Channels + "/" + channel.Id + "/test", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(failed.Outcome == NotificationOutcomeEnum.Failed && failed.StatusCode == 400, "failure is a 200 with the outcome");
                Check.True(failed.Reason == NotificationReasonEnum.HttpStatus && failed.ReasonUntilUtc == null && failed.Error != null && failed.Error.Contains("400"), "reason beside the English detail");
                NotificationChannel after = await f.JsonAsync<NotificationChannel>(HttpMethod.Get, _Channels + "/" + channel.Id, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(after.LastDeliveredUtc != null && after.LastFailure != null && after.LastFailure.Contains("400") && after.LastFailureReason == NotificationReasonEnum.HttpStatus, "results stored on the channel");

                EnumerationResult<NotificationDelivery> all = await f.JsonAsync<EnumerationResult<NotificationDelivery>>(HttpMethod.Get, _Deliveries + "?createdAfterUtc=" + Uri.EscapeDataString(before.ToString("o")), admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.Equal(2, all.Objects.Count, "both listed");
                Check.True(all.Objects.All(d => d.TargetName == "Home hook" && d.TargetId == channel.Id), "target name filled in");
                Check.True(all.Objects[0].CreatedUtc >= all.Objects[1].CreatedUtc, "newest first");
                EnumerationResult<NotificationDelivery> failures = await f.JsonAsync<EnumerationResult<NotificationDelivery>>(HttpMethod.Get, _Deliveries + "?outcome=Failed", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(failures.Objects.Count == 1 && failures.Objects[0].Id == failed.Id && failures.Objects[0].Reason == NotificationReasonEnum.HttpStatus, "outcome filter, with the stored reason");
                EnumerationResult<NotificationDelivery> none = await f.JsonAsync<EnumerationResult<NotificationDelivery>>(HttpMethod.Get, _Deliveries + "?createdBeforeUtc=" + Uri.EscapeDataString(before.ToString("o")), admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.Equal(0, none.Objects.Count, "created before filter");
                EnumerationResult<NotificationDelivery> byCamera = await f.JsonAsync<EnumerationResult<NotificationDelivery>>(HttpMethod.Post, _Deliveries + "/enumerate", admin, new NotificationDeliveryQuery { CameraId = "cam_none" }, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.Equal(0, byCamera.Objects.Count, "camera filter");
                await f.ExpectAsync(HttpMethod.Post, _Channels + "/nch_missing/test", admin, null, HttpStatusCode.NotFound, ct).ConfigureAwait(false);

                NotificationDevice phone = await f.JsonAsync<NotificationDevice>(HttpMethod.Post, _Devices + "/register", admin, Register(Token(), "Phone", null), HttpStatusCode.Created, ct).ConfigureAwait(false);
                NotificationDelivery skipped = await f.JsonAsync<NotificationDelivery>(HttpMethod.Post, _Devices + "/" + phone.Id + "/test", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(skipped.Outcome == NotificationOutcomeEnum.Skipped && skipped.Sender == NotificationSenderTypeEnum.Relay && skipped.TargetName == "Phone", "phones are skipped while the relay is off");
                Check.True(skipped.Reason == NotificationReasonEnum.RelayOff, "the reason says the relay is off");
                string raw = await f.ExpectAsync(HttpMethod.Get, _Deliveries + "/" + skipped.Id, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                using (JsonDocument json = JsonDocument.Parse(raw))
                {
                    Check.Equal("RelayOff", json.RootElement.GetProperty("Reason").GetString(), "the reason is a string");
                    Check.True(json.RootElement.GetProperty("ReasonUntilUtc").ValueKind == JsonValueKind.Null, "no end time");
                }
            }
        }

        private static async Task RelayAsync(CancellationToken ct)
        {
            ServerFixture f = await ServerFixture.SharedAsync(ct).ConfigureAwait(false);
            string admin = await f.AdminAsync(ct).ConfigureAwait(false);
            RelayStatus status = await f.JsonAsync<RelayStatus>(HttpMethod.Get, _Relay, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.True(!status.Enabled && !status.Registered && status.Url == NotificationRelaySettings.DefaultUrl && status.ServerId == null && status.DeviceCount == 0, "status from the settings");
            string post = await f.ExpectAsync(HttpMethod.Post, _Relay + "/register", admin, null, HttpStatusCode.Conflict, ct).ConfigureAwait(false);
            Check.True(post.Contains("The relay is off"), "registering needs the relay on");
            RelayStatus forgotten = await f.JsonAsync<RelayStatus>(HttpMethod.Delete, _Relay + "/register", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.True(!forgotten.Registered && forgotten.ServerId == null, "leaving without keys changes nothing");
            await f.ExpectAsync(HttpMethod.Get, _Relay, null, null, HttpStatusCode.Unauthorized, ct).ConfigureAwait(false);
        }

        private static async Task SettingsAsync(CancellationToken ct)
        {
            using (ServerFixture f = await ServerFixture.StartAsync(s =>
            {
                s.Notifications.Relay.AccessKey = "relay-access-key-0001";
                s.Notifications.Relay.SecretKey = "relay-secret-key-0002";
                // Never the real relay: nothing listens on this port.
                s.Notifications.Relay.Url = "http://127.0.0.1:" + FakeExpoPush.FreePort();
            }, null, ct).ConfigureAwait(false))
            {
                string admin = await f.AdminAsync(ct).ConfigureAwait(false);
                string text = await f.ExpectAsync(HttpMethod.Get, "/v1.0/settings", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(!text.Contains("relay-secret-key-0002") && text.Contains("0002"), "secret key masked");
                WinkSettings settings = Wink.Core.Serialization.WinkSerializer.Deserialize<SettingsResponse>(text)!.Settings;
                settings.Notifications.Relay.Enable = true;
                settings.Notifications.IncludeCameraNames = false;
                settings.Notifications.PublicUrl = "https://wink.example.com/";
                settings.Notifications.Relay.AccessKey = "changed-by-a-client";
                await f.ExpectAsync(HttpMethod.Put, "/v1.0/settings", admin, settings, HttpStatusCode.OK, ct).ConfigureAwait(false);

                NotificationSettings stored = f.Settings.Settings.Notifications;
                Check.True(stored.Relay.Enable && !stored.IncludeCameraNames && stored.PublicUrl == "https://wink.example.com", "changed");
                Check.Equal("relay-access-key-0001", stored.Relay.AccessKey, "access key is read-only");
                Check.Equal("relay-secret-key-0002", stored.Relay.SecretKey, "masked secret restored");
                RelayStatus status = await f.JsonAsync<RelayStatus>(HttpMethod.Get, _Relay, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(status.Enabled && status.Registered && status.LastError != null, "status follows the settings, and shows that the relay cannot be reached");

                settings = Wink.Core.Serialization.WinkSerializer.Deserialize<SettingsResponse>(await f.ExpectAsync(HttpMethod.Get, "/v1.0/settings", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false))!.Settings;
                settings.Notifications.Relay.Url = "http://relay.example.com";
                await f.ExpectAsync(HttpMethod.Put, "/v1.0/settings", admin, settings, HttpStatusCode.BadRequest, ct).ConfigureAwait(false);
                settings.Notifications.Relay.Url = "http://127.0.0.1:8100";
                settings.Notifications.PublicUrl = "https://wink.example.com/?a=1";
                await f.ExpectAsync(HttpMethod.Put, "/v1.0/settings", admin, settings, HttpStatusCode.BadRequest, ct).ConfigureAwait(false);
                settings.Notifications.PublicUrl = null;
                await f.ExpectAsync(HttpMethod.Put, "/v1.0/settings", admin, settings, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.Equal("http://127.0.0.1:8100", f.Settings.Settings.Notifications.Relay.Url, "http on 127.0.0.1 is allowed");
            }
        }

        private static async Task RedactionAsync(CancellationToken ct)
        {
            ServerFixture f = await ServerFixture.SharedAsync(ct).ConfigureAwait(false);
            string admin = await f.AdminAsync(ct).ConfigureAwait(false);
            string token = Token();
            NotificationDevice phone = await f.JsonAsync<NotificationDevice>(HttpMethod.Post, _Devices + "/register", admin, Register(token, "Redacted phone", null), HttpStatusCode.Created, ct).ConfigureAwait(false);
            string secret = "redaction-secret-" + Guid.NewGuid().ToString("N");
            NotificationChannelSaveRequest save = new NotificationChannelSaveRequest { Name = "Redacted hook", Type = NotificationChannelTypeEnum.Webhook, Url = "https://hooks.example.com/x", Secret = secret, AllCameras = true, Active = false };
            NotificationChannel channel = await f.JsonAsync<NotificationChannel>(HttpMethod.Post, _Channels, admin, save, HttpStatusCode.Created, ct).ConfigureAwait(false);

            Check.True(await f.Server.FlushRequestHistoryAsync(5000, ct).ConfigureAwait(false), "flushed");
            EnumerationResult<RequestHistoryEntry> page = await f.JsonAsync<EnumerationResult<RequestHistoryEntry>>(HttpMethod.Post, "/v1.0/api/request-history/enumerate", admin, new RequestHistoryQuery { MaxResults = 1000 }, HttpStatusCode.OK, ct).ConfigureAwait(false);
            List<RequestHistoryEntry> entries = page.Objects.Where(e => e.Path.StartsWith("/api/v1/notifications/", StringComparison.Ordinal) && e.Method == "POST").ToList();
            Check.True(entries.Count >= 2, "captured");
            foreach (RequestHistoryEntry entry in entries)
            {
                string stored = await f.ExpectAsync(HttpMethod.Get, "/v1.0/api/request-history/" + entry.Id, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(!stored.Contains(token) && !stored.Contains(secret), "nothing secret in " + entry.Path);
            }

            RequestHistoryEntry register = entries.First(e => e.Path.EndsWith("/register", StringComparison.Ordinal));
            string full = await f.ExpectAsync(HttpMethod.Get, "/v1.0/api/request-history/" + register.Id, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.True(full.Contains("Redacted phone") && full.Contains("[redacted]"), "the rest of the body is kept");
            Check.Equal("{\"a\":{\"pushToken\":\"[redacted]\"},\"b\":[{\"SECRET\":\"[redacted]\"}],\"c\":1}", Wink.Server.Services.RequestHistoryCaptureService.RedactFields("{\"a\":{\"pushToken\":\"x\"},\"b\":[{\"SECRET\":\"y\"}],\"c\":1}"), "any depth, any case");
            Check.Equal("[redacted]", Wink.Server.Services.RequestHistoryCaptureService.RedactFields("{\"PushToken\":\"cut off"), "broken JSON is not kept");
            await f.ExpectAsync(HttpMethod.Delete, _Devices + "/" + phone.Id, admin, null, HttpStatusCode.NoContent, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Delete, _Channels + "/" + channel.Id, admin, null, HttpStatusCode.NoContent, ct).ConfigureAwait(false);
        }

        private static async Task CameraHookAsync(CancellationToken ct)
        {
            using (FakeWebhook hook = new FakeWebhook())
            using (ServerFixture f = await ServerFixture.StartAsync(s => s.Notifications.PublicUrl = "https://wink.example.com", null, ct).ConfigureAwait(false))
            {
                string admin = await f.AdminAsync(ct).ConfigureAwait(false);
                Camera camera = await f.JsonAsync<Camera>(HttpMethod.Post, "/api/v1/cameras", admin, new Camera { Name = "Porch", Hostname = "127.0.0.1", Active = false }, HttpStatusCode.Created, ct).ConfigureAwait(false);
                NotificationChannelSaveRequest save = new NotificationChannelSaveRequest { Name = "Porch hook", Type = NotificationChannelTypeEnum.Webhook, Url = hook.BaseUrl, AllCameras = false, CameraIds = new List<string> { camera.Id }, MotionAlerts = true, OfflineAlerts = true, Active = true };
                await f.JsonAsync<NotificationChannel>(HttpMethod.Post, _Channels, admin, save, HttpStatusCode.Created, ct).ConfigureAwait(false);

                CameraEvent motion = await f.Server.Context.Database.Events.CreateAsync(new CameraEvent { CameraId = camera.Id, EventType = CameraEventTypeEnum.Motion, StartUtc = DateTime.UtcNow }, ct).ConfigureAwait(false);
                f.Server.Context.Cameras.OnCameraEvent(camera, motion);
                Check.True(await hook.WaitForAsync(1, 10000, ct).ConfigureAwait(false), "alert arrived");
                using (JsonDocument json = JsonDocument.Parse(hook.Requests[0].Text))
                {
                    JsonElement root = json.RootElement;
                    Check.Equal(motion.Id, root.GetProperty("EventId").GetString(), "event");
                    Check.Equal("Motion at Porch", root.GetProperty("Body").GetString(), "body");
                    Check.True(root.GetProperty("DashboardUrl").GetString()!.StartsWith("https://wink.example.com/dashboard/footage?camera=" + camera.Id, StringComparison.Ordinal), "dashboard link");
                    string snapshot = root.GetProperty("SnapshotUrl").GetString()!;
                    Check.True(snapshot.StartsWith("https://wink.example.com/api/v1/media/", StringComparison.Ordinal) && snapshot.EndsWith("/snapshot.jpg", StringComparison.Ordinal), "picture link");
                    string path = snapshot.Substring("https://wink.example.com".Length);
                    await f.ExpectAsync(HttpMethod.Get, path, null, null, HttpStatusCode.NotFound, ct).ConfigureAwait(false);
                }

                Check.True(hook.Requests[0].Header(WebhookNotificationSender.SignatureHeader) == null, "unsigned without a secret");
            }
        }

        private static NotificationDeviceRegisterRequest Register(string token, string name, string? locale)
        {
            return new NotificationDeviceRegisterRequest { PushToken = token, Platform = NotificationPlatformEnum.Ios, Name = name, AppVersion = "1.0.0", Locale = locale };
        }

        private static NotificationChannelSaveRequest Ntfy(string url, string? secret)
        {
            NotificationChannelSaveRequest save = new NotificationChannelSaveRequest { Name = "ntfy", Type = NotificationChannelTypeEnum.Ntfy, Url = url, Topic = "wink", AllCameras = true, MotionAlerts = true, OfflineAlerts = true, AttachSnapshot = true, Active = true };
            if (secret != null) save.Secret = secret;
            return save;
        }

        private static bool SecretSet(string channelJson)
        {
            using (JsonDocument json = JsonDocument.Parse(channelJson))
            {
                return json.RootElement.GetProperty("SecretSet").GetBoolean();
            }
        }

        private static string Token()
        {
            return "ExponentPushToken[" + Guid.NewGuid().ToString("N") + "]";
        }

        private static NotificationDevice ReadDevice(string text)
        {
            return Wink.Core.Serialization.WinkSerializer.Deserialize<NotificationDevice>(text)!;
        }

        private static NotificationChannel ReadChannel(string text)
        {
            return Wink.Core.Serialization.WinkSerializer.Deserialize<NotificationChannel>(text)!;
        }

        private static async Task<TestUser> AddUserAsync(ServerFixture f, string admin, CancellationToken ct)
        {
            string email = "u" + Guid.NewGuid().ToString("N") + "@example.com";
            UserAccount user = await f.JsonAsync<UserAccount>(HttpMethod.Post, "/api/v1/users", admin, new UserAccount { Email = email, Password = TestUser.Password }, HttpStatusCode.Created, ct).ConfigureAwait(false);
            return new TestUser(user.Id, email, await f.SignInAsync(email, TestUser.Password, ct).ConfigureAwait(false));
        }
    }
}

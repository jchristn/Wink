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
    using Wink.Core.Enums;
    using Wink.Core.Models;
    using Wink.Core.Notifications;
    using Wink.Core.Requests;
    using Wink.Core.Responses;
    using Wink.Core.Settings;

    /// <summary>
    /// Wink and the relay together: Wink's routes register this server and its phones at a relay running in process, a
    /// camera event becomes an alert that reaches the fake Expo in each phone's language, a token Expo no longer takes
    /// turns the phone off in Wink, leaving the relay clears everything, and with the relay off only ntfy and webhooks
    /// get the alert.
    /// </summary>
    public static class NotificationEndToEndSuite
    {
        private const string _Id = "NotificationEndToEnd";
        private const string _Devices = "/api/v1/notifications/devices";
        private const string _Channels = "/api/v1/notifications/channels";
        private const string _Relay = "/api/v1/notifications/relay";

        /// <summary>
        /// Build the suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Create()
        {
            return new TestSuiteDescriptor(_Id, "Alerts through the relay", new TestCaseDescriptor[]
            {
                new TestCaseDescriptor(_Id, "Register", "Turning the relay on and registering through Wink registers the server and every phone, idempotently, with audit records", RegisterAsync),
                new TestCaseDescriptor(_Id, "Motion", "A FakeCamera motion event reaches Expo with the right token, title, body, and IDs in English and German", MotionAsync, new string[] { "ffmpeg" }, TestEnvironment.FfmpegSkipReason),
                new TestCaseDescriptor(_Id, "Languages", "Each phone gets the alert in its language, and IncludeCameraNames false gives the generic text", LanguagesAsync),
                new TestCaseDescriptor(_Id, "Batches", "Sixty phones go to the relay in batches of at most fifty", BatchesAsync),
                new TestCaseDescriptor(_Id, "Gone", "A DeviceNotRegistered ticket or receipt ends with the phone inactive in Wink, and the app brings it back", GoneAsync),
                new TestCaseDescriptor(_Id, "Forget", "Leaving the relay deletes the server there and clears the keys and every phone's link", ForgetAsync),
                new TestCaseDescriptor(_Id, "Unreachable", "A relay that cannot be reached gives 502 with the reason, and a phone still registers with the error recorded", UnreachableAsync),
                new TestCaseDescriptor(_Id, "RelayOff", "With the relay off only ntfy and webhook channels get the alert", RelayOffAsync)
            });
        }

        private static async Task RegisterAsync(CancellationToken ct)
        {
            await using (RelayFixture relay = await StartRelayAsync(ct).ConfigureAwait(false))
            using (ServerFixture f = await StartWinkAsync(relay, false, ct).ConfigureAwait(false))
            {
                string admin = await f.AdminAsync(ct).ConfigureAwait(false);
                NotificationDevice early = await RegisterPhoneAsync(f, admin, Token("early"), "en", HttpStatusCode.Created, ct).ConfigureAwait(false);
                Check.True(!await LinkedAsync(f, admin, early.Id, ct).ConfigureAwait(false), "a phone registered while the relay is off stays here");

                string refused = await f.ExpectAsync(HttpMethod.Post, _Relay + "/register", admin, null, HttpStatusCode.Conflict, ct).ConfigureAwait(false);
                Check.True(refused.Contains("The relay is off"), "registering needs the relay on: " + refused);

                await SetRelayAsync(f, true, null, ct).ConfigureAwait(false);
                RelayStatus status = await f.JsonAsync<RelayStatus>(HttpMethod.Post, _Relay + "/register", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(status.Enabled && status.Registered && !String.IsNullOrEmpty(status.ServerId) && status.Url == relay.BaseUrl, "registered");
                Check.True(status.LastContactUtc != null && status.LastError == null, "contact recorded");
                Check.Equal(1L, status.DeviceCount, "the waiting phone joined the relay");
                string accessKey = f.Settings.Settings.Notifications.Relay.AccessKey!;
                string secretKey = f.Settings.Settings.Notifications.Relay.SecretKey!;
                Check.True(!String.IsNullOrEmpty(accessKey) && !String.IsNullOrEmpty(secretKey), "keys stored");
                string settingsText = await f.ExpectAsync(HttpMethod.Get, "/v1.0/settings", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(!settingsText.Contains(secretKey), "the secret key is masked");

                NotificationDevice joined = await f.JsonAsync<NotificationDevice>(HttpMethod.Get, _Devices + "/" + early.Id, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(await LinkedAsync(f, admin, joined.Id, ct).ConfigureAwait(false), "the waiting phone is linked");

                string laterToken = Token("later");
                NotificationDevice later = await RegisterPhoneAsync(f, admin, laterToken, "de", HttpStatusCode.Created, ct).ConfigureAwait(false);
                Check.True(await LinkedAsync(f, admin, later.Id, ct).ConfigureAwait(false) && later.LastFailure == null, "a new phone joins the relay at once");
                NotificationDevice again = await RegisterPhoneAsync(f, admin, laterToken, "de", HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(again.Id == later.Id && await LinkedAsync(f, admin, again.Id, ct).ConfigureAwait(false), "registering again refreshes it");
                string laterRelayId = (await f.Server.Context.Database.NotificationDevices.ReadAsync(later.Id, ct).ConfigureAwait(false))!.RelayDeviceId!;

                RelayStatus same = await f.JsonAsync<RelayStatus>(HttpMethod.Post, _Relay + "/register", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(same.ServerId == status.ServerId && same.DeviceCount == 2, "registering again keeps the server: " + same.DeviceCount);
                Check.Equal(accessKey, f.Settings.Settings.Notifications.Relay.AccessKey, "keys kept");

                // A phone that lost its link, as when the relay no longer knows it, joins again on Register again.
                await f.Server.Context.Database.NotificationDevices.SetRelayDeviceIdAsync(later.Id, null, ct).ConfigureAwait(false);
                Check.True(!await LinkedAsync(f, admin, later.Id, ct).ConfigureAwait(false), "the link is gone");
                RelayStatus rejoined = await f.JsonAsync<RelayStatus>(HttpMethod.Post, _Relay + "/register", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(rejoined.ServerId == status.ServerId && await LinkedAsync(f, admin, later.Id, ct).ConfigureAwait(false), "registering again brings back a phone without a link");
                laterRelayId = (await f.Server.Context.Database.NotificationDevices.ReadAsync(later.Id, ct).ConfigureAwait(false))!.RelayDeviceId!;

                await f.ExpectAsync(HttpMethod.Delete, _Devices + "/" + later.Id, admin, null, HttpStatusCode.NoContent, ct).ConfigureAwait(false);
                await RelayFixture.StatusAsync(await relay.SignedAsync(accessKey, secretKey, HttpMethod.Delete, "/v1.0/devices/" + laterRelayId, null, ct).ConfigureAwait(false), 404, "the relay forgot the deleted phone").ConfigureAwait(false);
                RelayStatus fewer = await f.JsonAsync<RelayStatus>(HttpMethod.Get, _Relay, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.Equal(1L, fewer.DeviceCount, "one phone left at the relay");

                await WaitForAuditAsync(f, "Registered with the relay as server " + status.ServerId, ct).ConfigureAwait(false);
                await WaitForAuditAsync(f, "Already registered with the relay", ct).ConfigureAwait(false);
                await WaitForAuditAsync(f, "Could not register with the relay: it is off", ct).ConfigureAwait(false);
            }
        }

        private static async Task MotionAsync(CancellationToken ct)
        {
            using (FakeCamera source = new FakeCamera())
            await using (RelayFixture relay = await StartRelayAsync(ct).ConfigureAwait(false))
            using (ServerFixture f = await StartWinkAsync(relay, true, ct, s =>
            {
                s.Recording.SegmentSeconds = 5;
                s.Recording.MotionPaddingSeconds = 0;
                s.Motion.CooldownSeconds = 2;
            }).ConfigureAwait(false))
            {
                string admin = await f.AdminAsync(ct).ConfigureAwait(false);
                await f.JsonAsync<RelayStatus>(HttpMethod.Post, _Relay + "/register", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                string english = Token("motionen");
                string german = Token("motionde");
                await RegisterPhoneAsync(f, admin, english, "en-US", HttpStatusCode.Created, ct).ConfigureAwait(false);
                await RegisterPhoneAsync(f, admin, german, "de", HttpStatusCode.Created, ct).ConfigureAwait(false);

                Camera camera = await f.JsonAsync<Camera>(HttpMethod.Post, "/api/v1/cameras", admin,
                    new Camera { Name = "Driveway", MainStreamUrl = source.BaseUrl + "/moving.ts", RecordingMode = RecordingModeEnum.Motion, MotionSensitivity = 80 }, HttpStatusCode.Created, ct).ConfigureAwait(false);

                JsonElement en = await WaitForMessageAsync(relay, english, "Motion", 60000, ct).ConfigureAwait(false);
                JsonElement de = await WaitForMessageAsync(relay, german, "Motion", 10000, ct).ConfigureAwait(false);
                EnumerationResult<CameraEvent> events = await f.JsonAsync<EnumerationResult<CameraEvent>>(HttpMethod.Get, "/api/v1/events?eventType=Motion&cameraId=" + camera.Id, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(events.Objects.Count > 0, "a motion event");

                CheckMessage(en, "Driveway", "Motion at Driveway", camera.Id, "Motion", "English");
                CheckMessage(de, "Driveway", AlertText.Body("de", NotificationEventTypeEnum.Motion, "Driveway", true), camera.Id, "Motion", "German");
                Check.True(de.GetProperty("body").GetString() != "Motion at Driveway", "German is not English");
                string eventId = en.GetProperty("data").GetProperty("EventId").GetString()!;
                Check.True(events.Objects.Any(e => e.Id == eventId), "the alert names the motion event");
                Check.Equal(eventId, de.GetProperty("data").GetProperty("EventId").GetString(), "both phones name the same event");
            }
        }

        private static async Task LanguagesAsync(CancellationToken ct)
        {
            await using (RelayFixture relay = await StartRelayAsync(ct).ConfigureAwait(false))
            using (ServerFixture f = await StartWinkAsync(relay, true, ct).ConfigureAwait(false))
            {
                string admin = await f.AdminAsync(ct).ConfigureAwait(false);
                await f.JsonAsync<RelayStatus>(HttpMethod.Post, _Relay + "/register", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                string english = Token("langen");
                string german = Token("langde");
                NotificationDevice enPhone = await RegisterPhoneAsync(f, admin, english, "en", HttpStatusCode.Created, ct).ConfigureAwait(false);
                await RegisterPhoneAsync(f, admin, german, "de-AT", HttpStatusCode.Created, ct).ConfigureAwait(false);
                Camera camera = await AddCameraAsync(f, admin, "Back garden", ct).ConfigureAwait(false);

                CameraEvent motion = await EventAsync(f, camera, CameraEventTypeEnum.Motion, ct).ConfigureAwait(false);
                JsonElement en = await WaitForMessageAsync(relay, english, "Motion", 10000, ct).ConfigureAwait(false);
                JsonElement de = await WaitForMessageAsync(relay, german, "Motion", 10000, ct).ConfigureAwait(false);
                CheckMessage(en, "Back garden", "Motion at Back garden", camera.Id, "Motion", "English");
                CheckMessage(de, "Back garden", AlertText.Body("de", NotificationEventTypeEnum.Motion, "Back garden", true), camera.Id, "Motion", "German");
                Check.Equal(motion.Id, en.GetProperty("data").GetProperty("EventId").GetString(), "event ID");
                Check.True(de.GetProperty("body").GetString()!.Contains("Back garden") && de.GetProperty("body").GetString() != "Motion at Back garden", "German with the name");

                await f.Server.Context.Notifications.FlushAsync(10000, ct).ConfigureAwait(false);
                NotificationDevice delivered = await f.JsonAsync<NotificationDevice>(HttpMethod.Get, _Devices + "/" + enPhone.Id, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(delivered.LastDeliveredUtc != null && delivered.LastFailure == null, "delivered");

                await SetNamesAsync(f, false, ct).ConfigureAwait(false);
                relay.Expo.Messages.Clear();
                CameraEvent offline = await EventAsync(f, camera, CameraEventTypeEnum.CameraOffline, ct).ConfigureAwait(false);
                JsonElement enGeneric = await WaitForMessageAsync(relay, english, "Offline", 10000, ct).ConfigureAwait(false);
                JsonElement deGeneric = await WaitForMessageAsync(relay, german, "Offline", 10000, ct).ConfigureAwait(false);
                CheckMessage(enGeneric, AlertText.Get("en", "appName"), AlertText.Body("en", NotificationEventTypeEnum.CameraOffline, null, false), camera.Id, "Offline", "English generic");
                CheckMessage(deGeneric, AlertText.Get("de", "appName"), AlertText.Body("de", NotificationEventTypeEnum.CameraOffline, null, false), camera.Id, "Offline", "German generic");
                Check.True(!enGeneric.GetRawText().Contains("Back garden") && !deGeneric.GetRawText().Contains("Back garden"), "no camera name anywhere in the push");
                Check.Equal(offline.Id, enGeneric.GetProperty("data").GetProperty("EventId").GetString(), "offline event ID");

                // The alert text is never logged, by Wink or by the relay.
                string winkLog = File.Exists(f.LogFile) ? await File.ReadAllTextAsync(f.LogFile, ct).ConfigureAwait(false) : String.Empty;
                string relayLog = File.Exists(relay.LogFile) ? await File.ReadAllTextAsync(relay.LogFile, ct).ConfigureAwait(false) : String.Empty;
                string germanBody = AlertText.Body("de", NotificationEventTypeEnum.Motion, "Back garden", true);
                Check.True(!winkLog.Contains("Motion at Back garden") && !winkLog.Contains(germanBody), "Wink's log has no alert text");
                Check.True(!relayLog.Contains("Motion at Back garden") && !relayLog.Contains(germanBody), "the relay's log has no alert text");
            }
        }

        private static async Task BatchesAsync(CancellationToken ct)
        {
            await using (RelayFixture relay = await StartRelayAsync(ct).ConfigureAwait(false))
            using (ServerFixture f = await StartWinkAsync(relay, true, ct).ConfigureAwait(false))
            {
                string admin = await f.AdminAsync(ct).ConfigureAwait(false);
                await f.JsonAsync<RelayStatus>(HttpMethod.Post, _Relay + "/register", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                List<string> tokens = new List<string>();
                for (int i = 0; i < 60; i++)
                {
                    string token = Token("batch" + i);
                    tokens.Add(token);
                    await RegisterPhoneAsync(f, admin, token, "en", HttpStatusCode.Created, ct).ConfigureAwait(false);
                }

                Camera camera = await AddCameraAsync(f, admin, "Gate", ct).ConfigureAwait(false);
                int before = relay.Expo.SendRequests;
                await EventAsync(f, camera, CameraEventTypeEnum.Motion, ct).ConfigureAwait(false);
                Check.True(await f.Server.Context.Notifications.FlushAsync(20000, ct).ConfigureAwait(false), "alerts sent");
                Check.Equal(2, relay.Expo.SendRequests - before, "two relay requests reach Expo: 50 and 10");
                HashSet<string> reached = new HashSet<string>(relay.Expo.Messages.Select(m => Parse(m).GetProperty("to").GetString()!), StringComparer.Ordinal);
                Check.True(tokens.All(t => reached.Contains(t)), "every phone reached");

                EnumerationResult<NotificationDelivery> deliveries = await f.JsonAsync<EnumerationResult<NotificationDelivery>>(HttpMethod.Get, "/api/v1/notifications/deliveries?cameraId=" + camera.Id + "&maxResults=1000", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(deliveries.Objects.Count == 60 && deliveries.Objects.All(d => d.Outcome == NotificationOutcomeEnum.Delivered && d.Attempts == 1), "sixty deliveries");
            }
        }

        private static async Task GoneAsync(CancellationToken ct)
        {
            await using (RelayFixture relay = await StartRelayAsync(ct).ConfigureAwait(false))
            using (ServerFixture f = await StartWinkAsync(relay, true, ct).ConfigureAwait(false))
            {
                string admin = await f.AdminAsync(ct).ConfigureAwait(false);
                await f.JsonAsync<RelayStatus>(HttpMethod.Post, _Relay + "/register", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                string goneToken = Token("Gone");
                string lateToken = Token("Late");
                NotificationDevice gone = await RegisterPhoneAsync(f, admin, goneToken, "en", HttpStatusCode.Created, ct).ConfigureAwait(false);
                NotificationDevice late = await RegisterPhoneAsync(f, admin, lateToken, "en", HttpStatusCode.Created, ct).ConfigureAwait(false);
                Camera camera = await AddCameraAsync(f, admin, "Shed", ct).ConfigureAwait(false);

                await EventAsync(f, camera, CameraEventTypeEnum.Motion, ct).ConfigureAwait(false);
                Check.True(await f.Server.Context.Notifications.FlushAsync(10000, ct).ConfigureAwait(false), "first alert sent");
                NotificationDevice goneAfter = await f.JsonAsync<NotificationDevice>(HttpMethod.Get, _Devices + "/" + gone.Id, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(!goneAfter.Active && goneAfter.InactiveReason == NotificationInactiveReasonEnum.TokenExpired, "a DeviceNotRegistered ticket turns the phone off");
                NotificationDelivery goneDelivery = await LastDeliveryAsync(f, admin, gone.Id, ct).ConfigureAwait(false);
                Check.True(goneDelivery.Outcome == NotificationOutcomeEnum.Gone && goneDelivery.Attempts == 1, "gone, without retries");
                NotificationDevice lateAfter = await f.JsonAsync<NotificationDevice>(HttpMethod.Get, _Devices + "/" + late.Id, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(lateAfter.Active && (await LastDeliveryAsync(f, admin, late.Id, ct).ConfigureAwait(false)).Outcome == NotificationOutcomeEnum.Delivered, "the late phone took the first alert");

                // Expo's receipt says the late phone is gone. The relay learns it, and the next alert tells Wink.
                await relay.Relay.Context.Receipts.RunOnceAsync(ct).ConfigureAwait(false);
                await EventAsync(f, camera, CameraEventTypeEnum.Motion, ct).ConfigureAwait(false);
                Check.True(await f.Server.Context.Notifications.FlushAsync(10000, ct).ConfigureAwait(false), "second alert sent");
                lateAfter = await f.JsonAsync<NotificationDevice>(HttpMethod.Get, _Devices + "/" + late.Id, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(!lateAfter.Active && lateAfter.InactiveReason == NotificationInactiveReasonEnum.TokenExpired, "a DeviceNotRegistered receipt turns the phone off");
                Check.Equal(NotificationOutcomeEnum.Gone, (await LastDeliveryAsync(f, admin, late.Id, ct).ConfigureAwait(false)).Outcome, "gone after the receipt");

                NotificationDevice back = await RegisterPhoneAsync(f, admin, lateToken, "en", HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(back.Active && await LinkedAsync(f, admin, back.Id, ct).ConfigureAwait(false), "the app registering again turns the phone back on");
                relay.Expo.Messages.Clear();
                await EventAsync(f, camera, CameraEventTypeEnum.Motion, ct).ConfigureAwait(false);
                await WaitForMessageAsync(relay, lateToken, "Motion", 10000, ct).ConfigureAwait(false);
            }
        }

        private static async Task ForgetAsync(CancellationToken ct)
        {
            await using (RelayFixture relay = await StartRelayAsync(ct).ConfigureAwait(false))
            using (ServerFixture f = await StartWinkAsync(relay, true, ct).ConfigureAwait(false))
            {
                string admin = await f.AdminAsync(ct).ConfigureAwait(false);
                RelayStatus registered = await f.JsonAsync<RelayStatus>(HttpMethod.Post, _Relay + "/register", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                string token = Token("forget");
                NotificationDevice phone = await RegisterPhoneAsync(f, admin, token, "en", HttpStatusCode.Created, ct).ConfigureAwait(false);
                Check.True(await LinkedAsync(f, admin, phone.Id, ct).ConfigureAwait(false), "linked");

                RelayStatus status = await f.JsonAsync<RelayStatus>(HttpMethod.Delete, _Relay + "/register", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(status.Enabled && !status.Registered && status.ServerId == null && status.DeviceCount == 0 && status.LastError == null, "status after leaving");
                Check.True(f.Settings.Settings.Notifications.Relay.AccessKey == null && f.Settings.Settings.Notifications.Relay.SecretKey == null, "keys cleared");
                NotificationDevice unlinked = await f.JsonAsync<NotificationDevice>(HttpMethod.Get, _Devices + "/" + phone.Id, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(!await LinkedAsync(f, admin, unlinked.Id, ct).ConfigureAwait(false) && unlinked.Active, "the phone stays here without a link");
                await RelayFixture.StatusAsync(await relay.AdminAsync(HttpMethod.Get, "/api/v1/servers/" + registered.ServerId, null, ct).ConfigureAwait(false), 404, "the relay deleted the server").ConfigureAwait(false);

                await f.JsonAsync<RelayStatus>(HttpMethod.Delete, _Relay + "/register", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                await WaitForAuditAsync(f, "Left the relay", ct).ConfigureAwait(false);

                Camera camera = await AddCameraAsync(f, admin, "Attic", ct).ConfigureAwait(false);
                int before = relay.Expo.SendRequests;
                await EventAsync(f, camera, CameraEventTypeEnum.Motion, ct).ConfigureAwait(false);
                Check.True(await f.Server.Context.Notifications.FlushAsync(10000, ct).ConfigureAwait(false), "alert handled");
                NotificationDelivery skipped = await LastDeliveryAsync(f, admin, phone.Id, ct).ConfigureAwait(false);
                Check.True(skipped.Outcome == NotificationOutcomeEnum.Skipped && skipped.Error!.Contains("not registered"), "skipped without keys: " + skipped.Error);
                Check.Equal(before, relay.Expo.SendRequests, "nothing sent");

                RelayStatus again = await f.JsonAsync<RelayStatus>(HttpMethod.Post, _Relay + "/register", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(again.Registered && again.ServerId != registered.ServerId && again.DeviceCount == 1, "registering again starts fresh and brings the phone");
            }
        }

        private static async Task UnreachableAsync(CancellationToken ct)
        {
            string dead = "http://127.0.0.1:" + FakeExpoPush.FreePort();
            using (ServerFixture f = await ServerFixture.StartAsync(s =>
            {
                s.Notifications.Relay.Enable = true;
                s.Notifications.Relay.Url = dead;
            }, null, ct).ConfigureAwait(false))
            {
                string admin = await f.AdminAsync(ct).ConfigureAwait(false);
                string text = await f.ExpectAsync(HttpMethod.Post, _Relay + "/register", admin, null, HttpStatusCode.BadGateway, ct).ConfigureAwait(false);
                Check.True(text.Contains("The relay at " + dead + " could not be reached"), "reason given: " + text);
                Check.True(f.Settings.Settings.Notifications.Relay.AccessKey == null, "no keys");
                await WaitForAuditAsync(f, "Could not register with the relay: The relay at " + dead, ct).ConfigureAwait(false);
            }

            using (ServerFixture f = await ServerFixture.StartAsync(s =>
            {
                s.Notifications.Relay.Enable = true;
                s.Notifications.Relay.Url = dead;
                s.Notifications.Relay.AccessKey = "relay-access-key-dead";
                s.Notifications.Relay.SecretKey = "relay-secret-key-dead";
            }, null, ct).ConfigureAwait(false))
            {
                string admin = await f.AdminAsync(ct).ConfigureAwait(false);
                NotificationDevice phone = await RegisterPhoneAsync(f, admin, Token("dead"), "en", HttpStatusCode.Created, ct).ConfigureAwait(false);
                Check.True(!await LinkedAsync(f, admin, phone.Id, ct).ConfigureAwait(false) && phone.LastFailure != null && phone.LastFailure.Contains("relay"), "registered here with the relay's error: " + phone.LastFailure);

                RelayStatus status = await f.JsonAsync<RelayStatus>(HttpMethod.Get, _Relay, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(status.Registered && status.ServerId == null && status.LastError != null && status.LastError.Contains("could not be reached"), "status shows the error: " + status.LastError);

                string text = await f.ExpectAsync(HttpMethod.Delete, _Relay + "/register", admin, null, HttpStatusCode.BadGateway, ct).ConfigureAwait(false);
                Check.True(text.Contains("could not be reached"), "reason given: " + text);
                Check.Equal("relay-access-key-dead", f.Settings.Settings.Notifications.Relay.AccessKey, "keys kept to try again");
            }
        }

        private static async Task RelayOffAsync(CancellationToken ct)
        {
            using (FakeNtfy ntfy = new FakeNtfy())
            using (FakeWebhook hook = new FakeWebhook())
            await using (RelayFixture relay = await StartRelayAsync(ct).ConfigureAwait(false))
            using (ServerFixture f = await StartWinkAsync(relay, true, ct).ConfigureAwait(false))
            {
                string admin = await f.AdminAsync(ct).ConfigureAwait(false);
                await f.JsonAsync<RelayStatus>(HttpMethod.Post, _Relay + "/register", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                NotificationDevice phone = await RegisterPhoneAsync(f, admin, Token("off"), "en", HttpStatusCode.Created, ct).ConfigureAwait(false);
                Check.True(await LinkedAsync(f, admin, phone.Id, ct).ConfigureAwait(false), "linked while on");
                await f.JsonAsync<NotificationChannel>(HttpMethod.Post, _Channels, admin, new NotificationChannelSaveRequest { Name = "Topic", Type = NotificationChannelTypeEnum.Ntfy, Url = ntfy.BaseUrl, Topic = "wink", Active = true }, HttpStatusCode.Created, ct).ConfigureAwait(false);
                await f.JsonAsync<NotificationChannel>(HttpMethod.Post, _Channels, admin, new NotificationChannelSaveRequest { Name = "Hook", Type = NotificationChannelTypeEnum.Webhook, Url = hook.BaseUrl, Active = true }, HttpStatusCode.Created, ct).ConfigureAwait(false);

                await SetRelayAsync(f, false, null, ct).ConfigureAwait(false);
                RelayStatus status = await f.JsonAsync<RelayStatus>(HttpMethod.Get, _Relay, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(!status.Enabled && status.Registered, "off, keys kept");

                Camera camera = await AddCameraAsync(f, admin, "Porch", ct).ConfigureAwait(false);
                int before = relay.Expo.SendRequests;
                await EventAsync(f, camera, CameraEventTypeEnum.Motion, ct).ConfigureAwait(false);
                Check.True(await ntfy.WaitForAsync(1, 10000, ct).ConfigureAwait(false), "ntfy got it");
                Check.True(await hook.WaitForAsync(1, 10000, ct).ConfigureAwait(false), "the webhook got it");
                Check.True(await f.Server.Context.Notifications.FlushAsync(10000, ct).ConfigureAwait(false), "alert handled");
                Check.Equal(before, relay.Expo.SendRequests, "nothing went through the relay");
                NotificationDelivery skipped = await LastDeliveryAsync(f, admin, phone.Id, ct).ConfigureAwait(false);
                Check.True(skipped.Outcome == NotificationOutcomeEnum.Skipped && skipped.Error!.Contains("relay is off"), "the phone is skipped");
            }
        }

        private static Task<RelayFixture> StartRelayAsync(CancellationToken ct)
        {
            return RelayFixture.StartAsync(s =>
            {
                s.Limits.DevicesPerServer = 200;
                s.Limits.RegistrationsPerIpPerHour = 100;
            }, RelayFixture.ExpoToken, ct);
        }

        private static Task<ServerFixture> StartWinkAsync(RelayFixture relay, bool enable, CancellationToken ct, Action<WinkSettings>? configure = null)
        {
            return ServerFixture.StartAsync(s =>
            {
                s.Notifications.Relay.Enable = enable;
                s.Notifications.Relay.Url = relay.BaseUrl;
                s.Notifications.CooldownSeconds = 0;
                configure?.Invoke(s);
            }, null, ct);
        }

        private static async Task SetRelayAsync(ServerFixture f, bool enable, string? url, CancellationToken ct)
        {
            WinkSettings settings = f.Settings.GetMasked().Settings;
            settings.Notifications.Relay.Enable = enable;
            if (url != null) settings.Notifications.Relay.Url = url;
            await f.Settings.UpdateAsync(settings, ct).ConfigureAwait(false);
        }

        private static async Task SetNamesAsync(ServerFixture f, bool include, CancellationToken ct)
        {
            WinkSettings settings = f.Settings.GetMasked().Settings;
            settings.Notifications.IncludeCameraNames = include;
            await f.Settings.UpdateAsync(settings, ct).ConfigureAwait(false);
        }

        private static Task<NotificationDevice> RegisterPhoneAsync(ServerFixture f, string admin, string token, string locale, HttpStatusCode status, CancellationToken ct)
        {
            NotificationDeviceRegisterRequest request = new NotificationDeviceRegisterRequest { PushToken = token, Platform = NotificationPlatformEnum.Android, Name = "Phone " + locale, AppVersion = "1.0.0", Locale = locale };
            return f.JsonAsync<NotificationDevice>(HttpMethod.Post, _Devices + "/register", admin, request, status, ct);
        }

        private static async Task<bool> LinkedAsync(ServerFixture f, string admin, string id, CancellationToken ct)
        {
            // RelayRegistered is computed from a field the API never returns, so it is read from the response text.
            string text = await f.ExpectAsync(HttpMethod.Get, _Devices + "/" + id, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.True(!text.Contains("RelayDeviceId"), "the relay's device ID is not returned");
            using (JsonDocument document = JsonDocument.Parse(text))
            {
                return document.RootElement.GetProperty("RelayRegistered").GetBoolean();
            }
        }

        private static Task<Camera> AddCameraAsync(ServerFixture f, string admin, string name, CancellationToken ct)
        {
            return f.JsonAsync<Camera>(HttpMethod.Post, "/api/v1/cameras", admin, new Camera { Name = name, Hostname = "127.0.0.1", Active = false }, HttpStatusCode.Created, ct);
        }

        private static async Task<CameraEvent> EventAsync(ServerFixture f, Camera camera, CameraEventTypeEnum type, CancellationToken ct)
        {
            CameraEvent cameraEvent = await f.Server.Context.Database.Events.CreateAsync(new CameraEvent { CameraId = camera.Id, EventType = type, StartUtc = DateTime.UtcNow }, ct).ConfigureAwait(false);
            f.Server.Context.Cameras.OnCameraEvent(camera, cameraEvent);
            return cameraEvent;
        }

        private static async Task<NotificationDelivery> LastDeliveryAsync(ServerFixture f, string admin, string targetId, CancellationToken ct)
        {
            EnumerationResult<NotificationDelivery> page = await f.JsonAsync<EnumerationResult<NotificationDelivery>>(HttpMethod.Get, "/api/v1/notifications/deliveries?targetId=" + targetId, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.True(page.Objects.Count > 0, "a delivery to " + targetId);
            return page.Objects[0];
        }

        private static async Task<JsonElement> WaitForMessageAsync(RelayFixture relay, string token, string eventType, int timeoutMs, CancellationToken ct)
        {
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (true)
            {
                foreach (string raw in relay.Expo.Messages.ToArray())
                {
                    JsonElement message = Parse(raw);
                    if (message.GetProperty("to").GetString() == token && message.GetProperty("data").GetProperty("EventType").GetString() == eventType) return message;
                }

                if (DateTime.UtcNow > deadline) break;
                await Task.Delay(50, ct).ConfigureAwait(false);
            }

            Check.True(false, "no " + eventType + " push to " + token + " within " + timeoutMs + " ms");
            throw new TimeoutException("No push arrived.");
        }

        private static async Task WaitForAuditAsync(ServerFixture f, string reasonStart, CancellationToken ct)
        {
            DateTime deadline = DateTime.UtcNow.AddSeconds(10);
            while (DateTime.UtcNow < deadline)
            {
                EnumerationResult<AuditRecord> page = await f.Server.Context.Database.AuditRecords.EnumerateAsync(new AuditRecordQuery { MaxResults = 1000 }, ct).ConfigureAwait(false);
                if (page.Objects.Any(r => r.ResourceType == ResourceTypeEnum.Notification && r.Reason != null && r.Reason.StartsWith(reasonStart, StringComparison.Ordinal))) return;
                await Task.Delay(100, ct).ConfigureAwait(false);
            }

            Check.True(false, "an audit record starting '" + reasonStart + "'");
        }

        private static void CheckMessage(JsonElement message, string title, string body, string cameraId, string eventType, string what)
        {
            Check.Equal(title, message.GetProperty("title").GetString(), what + " title");
            Check.Equal(body, message.GetProperty("body").GetString(), what + " body");
            JsonElement data = message.GetProperty("data");
            Check.Equal(cameraId, data.GetProperty("CameraId").GetString(), what + " camera ID");
            Check.Equal(eventType, data.GetProperty("EventType").GetString(), what + " event type");
            Check.True(!String.IsNullOrEmpty(data.GetProperty("EventId").GetString()), what + " event ID");
        }

        private static JsonElement Parse(string raw)
        {
            using (JsonDocument document = JsonDocument.Parse(raw))
            {
                return document.RootElement.Clone();
            }
        }

        private static string Token(string tag)
        {
            return "ExponentPushToken[" + tag + Guid.NewGuid().ToString("N").Substring(0, 12) + "]";
        }
    }
}

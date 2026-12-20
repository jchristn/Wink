namespace Test.Shared
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net.Http;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Wink.Core.Enums;
    using Wink.Core.Models;
    using Wink.Core.Notifications;

    /// <summary>
    /// Alert text in every language, and the ntfy and webhook senders against fake receivers.
    /// </summary>
    public static class NotificationSenderSuite
    {
        private const string _Id = "NotificationSender";
        private const string _Secret = "whsec-test-signing-secret";
        private static readonly string[] _Keys = new string[] { "appName", "motion", "motionGeneric", "offline", "offlineGeneric", "online", "onlineGeneric", "test", "testApp" };

        /// <summary>
        /// Build the suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Create()
        {
            return new TestSuiteDescriptor(_Id, "Alert senders", new TestCaseDescriptor[]
            {
                new TestCaseDescriptor(_Id, "AlertText", "Every language has every alert, with the camera name where it belongs and no dashes", AlertTextAsync),
                new TestCaseDescriptor(_Id, "Locales", "Regional and unknown languages fall back, and titles follow the camera name setting", LocalesAsync),
                new TestCaseDescriptor(_Id, "NtfyText", "A text alert is published as JSON with the topic, title, message, link, and token", NtfyTextAsync),
                new TestCaseDescriptor(_Id, "NtfyPicture", "An alert with a picture is a PUT of the JPEG to the topic with the text in the query", NtfyPictureAsync),
                new TestCaseDescriptor(_Id, "NtfyStatus", "Statuses map to delivered, rate limited, temporary, and permanent failures", NtfyStatusAsync),
                new TestCaseDescriptor(_Id, "Webhook", "A webhook gets the event as JSON, signed with HMAC-SHA256 over the timestamp and body", WebhookAsync),
                new TestCaseDescriptor(_Id, "WebhookUnsigned", "Without a secret there is no signature, and redirects are not followed", WebhookUnsignedAsync)
            });
        }

        private static Task AlertTextAsync(CancellationToken ct)
        {
            Check.Equal(12, AlertText.Locales.Count, "languages");
            foreach (string locale in new string[] { "en", "de", "es", "fr", "it", "pt", "ru", "ja", "zh", "ar", "hi", "ms" })
            {
                Check.True(AlertText.Locales.Contains(locale), locale + " is known");
                Check.Equal(locale, AlertText.Resolve(locale), locale + " resolves to itself");
                foreach (string key in _Keys)
                {
                    string text = AlertText.Get(locale, key);
                    Check.True(text.Length > 0, locale + " " + key + " has text");
                    Check.True(text.IndexOf('\u2014') < 0 && text.IndexOf('\u2013') < 0, locale + " " + key + " has no dashes");
                    if (key != "appName" && locale != "en") Check.True(text != AlertText.Get("en", key), locale + " " + key + " is translated");
                }

                Check.True(AlertText.Get(locale, "motion").Contains("{camera}"), locale + " motion names the camera");
                Check.True(AlertText.Get(locale, "offline").Contains("{camera}"), locale + " offline names the camera");
                Check.True(AlertText.Get(locale, "online").Contains("{camera}"), locale + " online names the camera");
                foreach (NotificationEventTypeEnum type in new NotificationEventTypeEnum[] { NotificationEventTypeEnum.Motion, NotificationEventTypeEnum.CameraOffline, NotificationEventTypeEnum.CameraOnline })
                {
                    string named = AlertText.Body(locale, type, "Driveway", true);
                    string generic = AlertText.Body(locale, type, "Driveway", false);
                    Check.True(named.Contains("Driveway") && !named.Contains("{camera}"), locale + " " + type + " with the name");
                    Check.True(!generic.Contains("Driveway") && !generic.Contains("{camera}"), locale + " " + type + " without the name");
                }
            }

            Check.Equal("Motion at Driveway", AlertText.Body("en", NotificationEventTypeEnum.Motion, "Driveway", true), "English motion");
            Check.Equal("Motion detected", AlertText.Body("en", NotificationEventTypeEnum.Motion, "Driveway", false), "English motion without the name");
            Check.Equal("Driveway went offline", AlertText.Body("en", NotificationEventTypeEnum.CameraOffline, "Driveway", true), "English offline");
            Check.Equal("Driveway is back online", AlertText.Body("en", NotificationEventTypeEnum.CameraOnline, "Driveway", true), "English online");
            return Task.CompletedTask;
        }

        private static Task LocalesAsync(CancellationToken ct)
        {
            Check.Equal("pt", AlertText.Resolve("pt-BR"), "pt-BR");
            Check.Equal("pt", AlertText.Resolve("pt_BR"), "pt_BR");
            Check.Equal("zh", AlertText.Resolve("zh-Hans-CN"), "zh-Hans-CN");
            Check.Equal("en", AlertText.Resolve("xx"), "unknown");
            Check.Equal("en", AlertText.Resolve(null), "none");
            Check.Equal("de", AlertText.Resolve(" DE "), "case and spaces");
            Check.Equal(AlertText.Get("pt", "motion"), AlertText.Get("pt-BR", "motion"), "pt-BR uses pt");

            Check.Equal("Driveway", AlertText.Title("de", NotificationEventTypeEnum.Motion, "Driveway", true), "title is the camera");
            Check.Equal("Wink", AlertText.Title("de", NotificationEventTypeEnum.Motion, "Driveway", false), "title without names");
            Check.Equal("Wink", AlertText.Title("en", NotificationEventTypeEnum.Test, "Driveway", true), "test title");
            Check.Equal("Wink", AlertText.Title("en", NotificationEventTypeEnum.Motion, null, true), "title without a camera");
            Check.Equal(AlertText.Get("ja", "test"), AlertText.Body("ja", NotificationEventTypeEnum.Test, null, true), "test body");

            // ntfy and webhooks send the same test text as phones, so it must not say that it reached a phone.
            Check.Equal("Test alert from Wink. Alerts arrive here.", AlertText.Body("en", NotificationEventTypeEnum.Test, null, true), "test body for any channel");

            // The Wink app opens when its alert is tapped, so its test alert says so.
            Check.Equal("Test alert from Wink. Tap here to open the app.", AlertText.AppBody("en", NotificationEventTypeEnum.Test, null, true), "test body for the app");
            Check.Equal(AlertText.Get("ja", "testApp"), AlertText.AppBody("ja", NotificationEventTypeEnum.Test, null, true), "app test body in Japanese");
            Check.Equal(AlertText.Body("en", NotificationEventTypeEnum.Motion, "Driveway", true), AlertText.AppBody("en", NotificationEventTypeEnum.Motion, "Driveway", true), "app motion body");
            return Task.CompletedTask;
        }

        private static async Task NtfyTextAsync(CancellationToken ct)
        {
            using (FakeNtfy ntfy = new FakeNtfy { AccessToken = "tk_ntfy_token_1234" })
            using (HttpClient http = Client())
            {
                NtfyNotificationSender sender = new NtfyNotificationSender(http, null);
                NotificationTarget target = NtfyTarget(ntfy.BaseUrl + "/", "front-door", "tk_ntfy_token_1234", false);
                NotificationSendResult result = await sender.SendAsync(Message(NotificationEventTypeEnum.CameraOffline), target, ct).ConfigureAwait(false);
                Check.Equal(NotificationOutcomeEnum.Delivered, result.Outcome, "delivered");
                Check.Equal(200, result.StatusCode, "status");

                FakeRequest request = ntfy.Requests.Single();
                Check.Equal("POST", request.Method, "method");
                Check.Equal("/", request.Path, "published to the root");
                using (JsonDocument json = JsonDocument.Parse(request.Text))
                {
                    JsonElement root = json.RootElement;
                    Check.Equal("front-door", root.GetProperty("topic").GetString(), "topic");
                    Check.Equal("Driveway", root.GetProperty("title").GetString(), "title");
                    Check.Equal("Driveway went offline", root.GetProperty("message").GetString(), "message");
                    Check.Equal("https://wink.example.com/dashboard/footage?camera=cam_1", root.GetProperty("click").GetString(), "click");
                    Check.Equal("rotating_light", root.GetProperty("tags")[0].GetString(), "offline tag");
                }

                NotificationSendResult wrong = await sender.SendAsync(Message(NotificationEventTypeEnum.Motion), NtfyTarget(ntfy.BaseUrl, "front-door", "tk_wrong", false), ct).ConfigureAwait(false);
                Check.True(wrong.Outcome == NotificationOutcomeEnum.Failed && wrong.StatusCode == 401 && !wrong.Temporary, "a wrong token is a permanent failure");
            }
        }

        private static async Task NtfyPictureAsync(CancellationToken ct)
        {
            using (FakeNtfy ntfy = new FakeNtfy())
            using (HttpClient http = Client())
            {
                byte[] jpeg = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 0xFF, 0xD9 };
                NtfyNotificationSender sender = new NtfyNotificationSender(http, new FixedSnapshotSource(jpeg));
                NotificationTarget target = NtfyTarget(ntfy.BaseUrl, "yard", null, true);
                target.Locale = "de";
                NotificationSendResult result = await sender.SendAsync(Message(NotificationEventTypeEnum.Motion), target, ct).ConfigureAwait(false);
                Check.Equal(NotificationOutcomeEnum.Delivered, result.Outcome, "delivered");

                FakeRequest request = ntfy.Requests.Single();
                Check.Equal("PUT", request.Method, "method");
                Check.Equal("/yard", request.Path, "to the topic");
                Check.True(request.Body.SequenceEqual(jpeg), "the picture is the body");
                Check.Equal("image/jpeg", request.ContentType, "content type");
                Check.Equal("Driveway", request.Query["title"], "title");
                Check.Equal(AlertText.Body("de", NotificationEventTypeEnum.Motion, "Driveway", true), request.Query["message"], "German message survives the query");
                Check.Equal("snapshot.jpg", request.Query["filename"], "file name");
                Check.True(request.Header("Authorization") == null, "no token when none is set");

                ntfy.Clear();
                NtfyNotificationSender none = new NtfyNotificationSender(http, new FixedSnapshotSource(null));
                await none.SendAsync(Message(NotificationEventTypeEnum.Motion), target, ct).ConfigureAwait(false);
                Check.Equal("POST", ntfy.Requests.Single().Method, "text when there is no picture");
            }
        }

        private static async Task NtfyStatusAsync(CancellationToken ct)
        {
            using (FakeNtfy ntfy = new FakeNtfy())
            using (HttpClient http = Client())
            {
                NtfyNotificationSender sender = new NtfyNotificationSender(http, null);
                NotificationTarget target = NtfyTarget(ntfy.BaseUrl, "t", null, false);
                ntfy.Answer(429, 503, 400, 404);
                NotificationSendResult limited = await sender.SendAsync(Message(NotificationEventTypeEnum.Motion), target, ct).ConfigureAwait(false);
                Check.True(limited.Outcome == NotificationOutcomeEnum.RateLimited && limited.Temporary, "429");
                NotificationSendResult busy = await sender.SendAsync(Message(NotificationEventTypeEnum.Motion), target, ct).ConfigureAwait(false);
                Check.True(busy.Outcome == NotificationOutcomeEnum.Failed && busy.Temporary && busy.StatusCode == 503, "503");
                NotificationSendResult bad = await sender.SendAsync(Message(NotificationEventTypeEnum.Motion), target, ct).ConfigureAwait(false);
                Check.True(bad.Outcome == NotificationOutcomeEnum.Failed && !bad.Temporary && bad.Error!.Contains("400"), "400");
                NotificationSendResult missing = await sender.SendAsync(Message(NotificationEventTypeEnum.Motion), target, ct).ConfigureAwait(false);
                Check.True(missing.Outcome == NotificationOutcomeEnum.Failed && !missing.Temporary, "404");
            }
        }

        private static async Task WebhookAsync(CancellationToken ct)
        {
            using (FakeWebhook hook = new FakeWebhook())
            using (HttpClient http = Client())
            {
                WebhookNotificationSender sender = new WebhookNotificationSender(http);
                NotificationMessage message = Message(NotificationEventTypeEnum.Motion);
                message.SnapshotUrl = "https://wink.example.com/api/v1/media/ticket/snapshot.jpg";
                NotificationSendResult result = await sender.SendAsync(message, WebhookTarget(hook.BaseUrl + "/hook?x=1", _Secret), ct).ConfigureAwait(false);
                Check.Equal(NotificationOutcomeEnum.Delivered, result.Outcome, "delivered");

                FakeRequest request = hook.Requests.Single();
                Check.Equal("POST", request.Method, "method");
                Check.Equal("/hook", request.Path, "path");
                Check.True(FakeWebhook.Verify(request, _Secret), "signature matches");
                Check.True(!FakeWebhook.Verify(request, _Secret + "x"), "another secret does not match");
                long stamp = Int64.Parse(request.Header(WebhookNotificationSender.TimestampHeader)!);
                Check.True(Math.Abs(DateTimeOffset.UtcNow.ToUnixTimeSeconds() - stamp) < 60, "timestamp is now, in seconds");
                Check.True(!request.Text.Contains(_Secret), "the secret is not in the body");
                using (JsonDocument json = JsonDocument.Parse(request.Text))
                {
                    JsonElement root = json.RootElement;
                    Check.Equal("evt_1", root.GetProperty("EventId").GetString(), "EventId");
                    Check.Equal("Motion", root.GetProperty("EventType").GetString(), "EventType");
                    Check.Equal("cam_1", root.GetProperty("CameraId").GetString(), "CameraId");
                    Check.Equal("Driveway", root.GetProperty("CameraName").GetString(), "CameraName");
                    Check.Equal("Motion at Driveway", root.GetProperty("Body").GetString(), "Body in English");
                    Check.Equal(message.SnapshotUrl, root.GetProperty("SnapshotUrl").GetString(), "SnapshotUrl");
                    Check.Equal(message.DashboardUrl, root.GetProperty("DashboardUrl").GetString(), "DashboardUrl");
                    Check.True(root.TryGetProperty("StartUtc", out _), "StartUtc");
                }

                hook.Answer(500);
                NotificationSendResult failed = await sender.SendAsync(message, WebhookTarget(hook.BaseUrl, _Secret), ct).ConfigureAwait(false);
                Check.True(failed.Outcome == NotificationOutcomeEnum.Failed && failed.Temporary, "500 is temporary");
            }
        }

        private static async Task WebhookUnsignedAsync(CancellationToken ct)
        {
            using (FakeWebhook hook = new FakeWebhook())
            using (HttpClient http = Client())
            {
                WebhookNotificationSender sender = new WebhookNotificationSender(http);
                await sender.SendAsync(Message(NotificationEventTypeEnum.Test), WebhookTarget(hook.BaseUrl, null), ct).ConfigureAwait(false);
                FakeRequest request = hook.Requests.Single();
                Check.True(request.Header(WebhookNotificationSender.SignatureHeader) == null && request.Header(WebhookNotificationSender.TimestampHeader) == null, "no signature");

                hook.Clear();
                hook.Answer(302);
                NotificationSendResult moved = await sender.SendAsync(Message(NotificationEventTypeEnum.Motion), WebhookTarget(hook.BaseUrl, null), ct).ConfigureAwait(false);
                Check.True(moved.Outcome == NotificationOutcomeEnum.Failed && moved.StatusCode == 302 && !moved.Temporary, "a redirect is a failure");
                Check.Equal(1, hook.Requests.Count, "the redirect was not followed");
                Check.True(System.Text.RegularExpressions.Regex.IsMatch(WebhookNotificationSender.Sign("k", "1", "{}"), "^[0-9a-f]{64}$"), "lowercase hex SHA-256");
            }
        }

        private static HttpClient Client()
        {
            return new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false }, true) { Timeout = TimeSpan.FromSeconds(30) };
        }

        private static NotificationMessage Message(NotificationEventTypeEnum type)
        {
            return new NotificationMessage
            {
                EventId = type == NotificationEventTypeEnum.Test ? null : "evt_1",
                EventType = type,
                CameraId = type == NotificationEventTypeEnum.Test ? null : "cam_1",
                CameraName = type == NotificationEventTypeEnum.Test ? null : "Driveway",
                StartUtc = DateTime.UtcNow,
                DashboardUrl = "https://wink.example.com/dashboard/footage?camera=cam_1",
                SnapshotWaitSeconds = 0
            };
        }

        private static NotificationTarget NtfyTarget(string url, string topic, string? token, bool attach)
        {
            NotificationChannel channel = new NotificationChannel { Name = "ntfy", Type = NotificationChannelTypeEnum.Ntfy, Url = url, Topic = topic, AttachSnapshot = attach };
            return new NotificationTarget { TargetType = NotificationTargetTypeEnum.Channel, Id = channel.Id, Name = channel.Name, Channel = channel, Secret = token };
        }

        private static NotificationTarget WebhookTarget(string url, string? secret)
        {
            NotificationChannel channel = new NotificationChannel { Name = "hook", Type = NotificationChannelTypeEnum.Webhook, Url = url };
            return new NotificationTarget { TargetType = NotificationTargetTypeEnum.Channel, Id = channel.Id, Name = channel.Name, Channel = channel, Secret = secret };
        }
    }
}

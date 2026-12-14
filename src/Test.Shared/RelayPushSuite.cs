namespace Test.Shared
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Net.Http;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Wink.Relay.Core.Enums;
    using Wink.Relay.Core.Models;
    using Wink.Relay.Core.Requests;
    using Wink.Relay.Core.Responses;
    using Wink.Relay.Core.Services;

    /// <summary>
    /// Sending alerts through the fake Expo: outcomes, provider failures, receipts, limits, validation, and that the alert text
    /// is never written anywhere.
    /// </summary>
    public static class RelayPushSuite
    {
        private const string _Id = "RelayPush";

        /// <summary>
        /// Build the suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Create()
        {
            return new TestSuiteDescriptor(_Id, "Relay pushes", new TestCaseDescriptor[]
            {
                new TestCaseDescriptor(_Id, "Accepted", "An alert reaches Expo with the title, body, data, and bearer token, and is recorded as Accepted", AcceptedAsync),
                new TestCaseDescriptor(_Id, "TicketErrors", "Ticket errors become Gone, RateLimited, or Failed, and gone devices become inactive", TicketErrorsAsync),
                new TestCaseDescriptor(_Id, "ProviderFailures", "Expo 429 backs off, Expo 500 and a wrong access token fail, and nothing throws", ProviderFailuresAsync),
                new TestCaseDescriptor(_Id, "Receipts", "Receipts settle pushes as Delivered, Gone, or Unknown", ReceiptsAsync),
                new TestCaseDescriptor(_Id, "Limits", "The device limit refuses one device, the server limit refuses the request with 429, and limits survive a restart", LimitsAsync),
                new TestCaseDescriptor(_Id, "Validation", "Bad alerts are refused with 400 and nothing is sent", ValidationAsync),
                new TestCaseDescriptor(_Id, "TextNeverStored", "The alert title and body appear in no database file, log, or captured request", TextNeverStoredAsync)
            });
        }

        /// <summary>
        /// Body of an alert.
        /// </summary>
        /// <param name="deviceIds">Devices.</param>
        /// <param name="title">Title.</param>
        /// <param name="body">Body, or null.</param>
        /// <returns>JSON.</returns>
        public static string AlertBody(IEnumerable<string> deviceIds, string title = "Motion", string? body = "Front door")
        {
            NotificationRequest request = new NotificationRequest
            {
                DeviceIds = deviceIds.ToList(),
                Title = title,
                Body = body,
                Data = new NotificationData { EventId = "evt_123", CameraId = "cam_456", EventType = NotificationEventTypeEnum.Motion }
            };

            return RelayFixture.Json(request);
        }

        /// <summary>
        /// Whether any file under a directory contains a text, in UTF-8 or UTF-16.
        /// </summary>
        /// <param name="directory">Directory.</param>
        /// <param name="text">Text.</param>
        /// <returns>True when found.</returns>
        public static bool DirectoryContains(string directory, string text)
        {
            byte[] utf8 = Encoding.UTF8.GetBytes(text);
            byte[] utf16 = Encoding.Unicode.GetBytes(text);
            foreach (string file in Directory.GetFiles(directory, "*", SearchOption.AllDirectories))
            {
                byte[] bytes;
                using (FileStream stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (MemoryStream copy = new MemoryStream())
                {
                    stream.CopyTo(copy);
                    bytes = copy.ToArray();
                }

                if (IndexOf(bytes, utf8) >= 0 || IndexOf(bytes, utf16) >= 0) return true;
            }

            return false;
        }

        private static async Task<NotificationResponse> SendAsync(RelayFixture relay, ServerRegisterResponse keys, IEnumerable<string> deviceIds, CancellationToken ct, string title = "Motion", string? body = "Front door")
        {
            return await RelayFixture.ReadAsync<NotificationResponse>(await relay.SignedAsync(keys, HttpMethod.Post, "/v1.0/notifications", AlertBody(deviceIds, title, body), ct).ConfigureAwait(false), 200, "send").ConfigureAwait(false);
        }

        private static async Task AcceptedAsync(CancellationToken ct)
        {
            {
                RelayFixture relay = await RelayFixture.StartAsync(null, RelayFixture.ExpoToken, ct).ConfigureAwait(false);
                try
                {
                    ServerRegisterResponse keys = await relay.RegisterAsync("Home", ct).ConfigureAwait(false);
                    RelayDevice device = await RelayDeviceSuite.AddDeviceAsync(relay, keys, "ExponentPushToken[ok-phone]", ct).ConfigureAwait(false);
                    NotificationResponse response = await SendAsync(relay, keys, new string[] { device.Id, device.Id }, ct).ConfigureAwait(false);
                    Check.Equal(1, response.Results.Count, "duplicates sent once");
                    Check.Equal("Accepted", response.Results[0].Outcome.ToString(), "outcome");
                    Check.Equal(1, response.AcceptedCount, "accepted count");

                    Check.Equal(1, relay.Expo.Messages.Count, "one message at Expo");
                    Check.Equal(0, relay.Expo.Unauthorized, "bearer token accepted");
                    relay.Expo.Messages.TryPeek(out string? raw);
                    using (JsonDocument message = JsonDocument.Parse(raw!))
                    {
                        JsonElement root = message.RootElement;
                        Check.Equal("ExponentPushToken[ok-phone]", root.GetProperty("to").GetString(), "to");
                        Check.Equal("Motion", root.GetProperty("title").GetString(), "title");
                        Check.Equal("Front door", root.GetProperty("body").GetString(), "body");
                        Check.Equal("evt_123", root.GetProperty("data").GetProperty("EventId").GetString(), "event");
                        Check.Equal("cam_456", root.GetProperty("data").GetProperty("CameraId").GetString(), "camera");
                        Check.Equal("Motion", root.GetProperty("data").GetProperty("EventType").GetString(), "event type");
                        Check.Equal("high", root.GetProperty("priority").GetString(), "priority");
                        Check.Equal("motion", root.GetProperty("channelId").GetString(), "channel");
                        Check.Equal(600, root.GetProperty("ttl").GetInt32(), "ttl");
                    }

                    PushRecord? push = await relay.Relay.Context.Database.Pushes.ReadAsync(response.Results[0].PushId!, ct).ConfigureAwait(false);
                    Check.True(push != null && push.Outcome == PushOutcomeEnum.Accepted && push.TicketId != null, "push record with a ticket");
                    RelayDevice? stored = await relay.Relay.Context.Database.Devices.ReadAsync(device.Id, ct).ConfigureAwait(false);
                    Check.True(stored!.LastPushUtc != null, "last push time");
                }
                finally
                {
                    await relay.DisposeAsync().ConfigureAwait(false);
                }
            }
        }

        private static async Task TicketErrorsAsync(CancellationToken ct)
        {
            {
                RelayFixture relay = await RelayFixture.StartAsync(null, RelayFixture.ExpoToken, ct).ConfigureAwait(false);
                try
                {
                    ServerRegisterResponse keys = await relay.RegisterAsync("Home", ct).ConfigureAwait(false);
                    RelayDevice ok = await RelayDeviceSuite.AddDeviceAsync(relay, keys, "ExponentPushToken[ok]", ct).ConfigureAwait(false);
                    RelayDevice gone = await RelayDeviceSuite.AddDeviceAsync(relay, keys, "ExponentPushToken[Gone]", ct).ConfigureAwait(false);
                    RelayDevice rate = await RelayDeviceSuite.AddDeviceAsync(relay, keys, "ExponentPushToken[Rate]", ct).ConfigureAwait(false);
                    RelayDevice creds = await RelayDeviceSuite.AddDeviceAsync(relay, keys, "ExponentPushToken[Creds]", ct).ConfigureAwait(false);

                    NotificationResponse response = await SendAsync(relay, keys, new string[] { ok.Id, gone.Id, rate.Id, creds.Id, "rdv_missing" }, ct).ConfigureAwait(false);
                    Dictionary<string, NotificationResult> byId = response.Results.ToDictionary(r => r.DeviceId);
                    Check.Equal("Accepted", byId[ok.Id].Outcome.ToString(), "ok");
                    Check.Equal("Gone", byId[gone.Id].Outcome.ToString(), "gone");
                    Check.Equal("RateLimited", byId[rate.Id].Outcome.ToString(), "rate");
                    Check.Equal("Failed", byId[creds.Id].Outcome.ToString(), "credentials");
                    Check.Equal("InvalidCredentials", byId[creds.Id].Reason, "credentials reason");
                    Check.Equal("NotFound", byId["rdv_missing"].Outcome.ToString(), "missing");
                    Check.Equal(1, relay.Expo.SendRequests, "one request for the batch");

                    RelayDevice? goneStored = await relay.Relay.Context.Database.Devices.ReadAsync(gone.Id, ct).ConfigureAwait(false);
                    Check.True(!goneStored!.Active, "gone device inactive");
                    RelayDevice? credsStored = await relay.Relay.Context.Database.Devices.ReadAsync(creds.Id, ct).ConfigureAwait(false);
                    Check.True(credsStored!.Active && credsStored.LastFailure == "InvalidCredentials", "failure recorded on the device");

                    NotificationResponse again = await SendAsync(relay, keys, new string[] { gone.Id }, ct).ConfigureAwait(false);
                    Check.Equal("Gone", again.Results[0].Outcome.ToString(), "inactive device answered without Expo");
                    Check.Equal(1, relay.Expo.SendRequests, "nothing sent for an inactive device");

                    await RelayFixture.StatusAsync(await relay.SignedAsync(keys, HttpMethod.Post, "/v1.0/devices", RelayDeviceSuite.DeviceBody("ExponentPushToken[Gone]"), ct).ConfigureAwait(false), 200, "register the gone token again").ConfigureAwait(false);
                    Check.True((await relay.Relay.Context.Database.Devices.ReadAsync(gone.Id, ct).ConfigureAwait(false))!.Active, "active again");
                }
                finally
                {
                    await relay.DisposeAsync().ConfigureAwait(false);
                }
            }
        }

        private static async Task ProviderFailuresAsync(CancellationToken ct)
        {
            {
                RelayFixture relay = await RelayFixture.StartAsync(null, RelayFixture.ExpoToken, ct).ConfigureAwait(false);
                try
                {
                    ServerRegisterResponse keys = await relay.RegisterAsync("Home", ct).ConfigureAwait(false);
                    RelayDevice device = await RelayDeviceSuite.AddDeviceAsync(relay, keys, "ExponentPushToken[ok]", ct).ConfigureAwait(false);

                    relay.Expo.NextStatus = 500;
                    NotificationResponse failed = await SendAsync(relay, keys, new string[] { device.Id }, ct).ConfigureAwait(false);
                    Check.Equal("Failed", failed.Results[0].Outcome.ToString(), "500");

                    relay.Expo.NextStatus = 429;
                    relay.Expo.RetryAfterSeconds = 30;
                    NotificationResponse limited = await SendAsync(relay, keys, new string[] { device.Id }, ct).ConfigureAwait(false);
                    Check.Equal("RateLimited", limited.Results[0].Outcome.ToString(), "429");
                    int requests = relay.Expo.SendRequests;
                    NotificationResponse backoff = await SendAsync(relay, keys, new string[] { device.Id }, ct).ConfigureAwait(false);
                    Check.Equal("RateLimited", backoff.Results[0].Outcome.ToString(), "backing off");
                    Check.Equal(requests, relay.Expo.SendRequests, "no request during the backoff");

                    ((ExpoPushSender)relay.Relay.Context.Sender).ResetBackoff();
                    NotificationResponse recovered = await SendAsync(relay, keys, new string[] { device.Id }, ct).ConfigureAwait(false);
                    Check.Equal("Accepted", recovered.Results[0].Outcome.ToString(), "after the backoff");
                }
                finally
                {
                    await relay.DisposeAsync().ConfigureAwait(false);
                }
            }

            {
                RelayFixture relay = await RelayFixture.StartAsync(null, "a-different-token", ct).ConfigureAwait(false);
                try
                {
                    ServerRegisterResponse keys = await relay.RegisterAsync("Home", ct).ConfigureAwait(false);
                    RelayDevice device = await RelayDeviceSuite.AddDeviceAsync(relay, keys, "ExponentPushToken[ok]", ct).ConfigureAwait(false);
                    NotificationResponse response = await SendAsync(relay, keys, new string[] { device.Id }, ct).ConfigureAwait(false);
                    Check.Equal("Failed", response.Results[0].Outcome.ToString(), "wrong Expo access token");
                    Check.Equal(1, relay.Expo.Unauthorized, "Expo refused the bearer token");
                }
                finally
                {
                    await relay.DisposeAsync().ConfigureAwait(false);
                }
            }

            {
                RelayFixture relay = await RelayFixture.StartAsync(s => s.Expo.BaseUrl = "http://127.0.0.1:" + FakeExpoPush.FreePort(), RelayFixture.ExpoToken, ct).ConfigureAwait(false);
                try
                {
                    ServerRegisterResponse keys = await relay.RegisterAsync("Home", ct).ConfigureAwait(false);
                    RelayDevice device = await RelayDeviceSuite.AddDeviceAsync(relay, keys, "ExponentPushToken[ok]", ct).ConfigureAwait(false);
                    NotificationResponse response = await SendAsync(relay, keys, new string[] { device.Id }, ct).ConfigureAwait(false);
                    Check.Equal("Failed", response.Results[0].Outcome.ToString(), "Expo unreachable");
                }
                finally
                {
                    await relay.DisposeAsync().ConfigureAwait(false);
                }
            }
        }

        private static async Task ReceiptsAsync(CancellationToken ct)
        {
            {
                RelayFixture relay = await RelayFixture.StartAsync(null, RelayFixture.ExpoToken, ct).ConfigureAwait(false);
                try
                {
                    ServerRegisterResponse keys = await relay.RegisterAsync("Home", ct).ConfigureAwait(false);
                    RelayDevice ok = await RelayDeviceSuite.AddDeviceAsync(relay, keys, "ExponentPushToken[ok]", ct).ConfigureAwait(false);
                    RelayDevice late = await RelayDeviceSuite.AddDeviceAsync(relay, keys, "ExponentPushToken[Late]", ct).ConfigureAwait(false);
                    RelayDevice missing = await RelayDeviceSuite.AddDeviceAsync(relay, keys, "ExponentPushToken[missing]", ct).ConfigureAwait(false);
                    RelayDevice young = await RelayDeviceSuite.AddDeviceAsync(relay, keys, "ExponentPushToken[young]", ct).ConfigureAwait(false);
                    NotificationResponse response = await SendAsync(relay, keys, new string[] { ok.Id, late.Id, missing.Id, young.Id }, ct).ConfigureAwait(false);
                    Check.Equal(4, response.AcceptedCount, "all accepted");
                    Dictionary<string, string> pushIds = response.Results.ToDictionary(r => r.DeviceId, r => r.PushId!);

                    PushRecord missingPush = (await relay.Relay.Context.Database.Pushes.ReadAsync(pushIds[missing.Id], ct).ConfigureAwait(false))!;
                    relay.Expo.MissingReceipts[missingPush.TicketId!] = true;
                    missingPush.CreatedUtc = DateTime.UtcNow.AddDays(-2);
                    await relay.Relay.Context.Database.Pushes.UpdateAsync(missingPush, ct).ConfigureAwait(false);
                    PushRecord youngPush = (await relay.Relay.Context.Database.Pushes.ReadAsync(pushIds[young.Id], ct).ConfigureAwait(false))!;
                    relay.Expo.MissingReceipts[youngPush.TicketId!] = true;

                    await Task.Delay(50, ct).ConfigureAwait(false);
                    int settled = await relay.Relay.Context.Receipts.RunOnceAsync(ct).ConfigureAwait(false);
                    Check.Equal(3, settled, "three settled");
                    Check.Equal(PushOutcomeEnum.Delivered, (await relay.Relay.Context.Database.Pushes.ReadAsync(pushIds[ok.Id], ct).ConfigureAwait(false))!.Outcome, "delivered");
                    Check.Equal(PushOutcomeEnum.Gone, (await relay.Relay.Context.Database.Pushes.ReadAsync(pushIds[late.Id], ct).ConfigureAwait(false))!.Outcome, "gone");
                    Check.Equal(PushOutcomeEnum.Unknown, (await relay.Relay.Context.Database.Pushes.ReadAsync(pushIds[missing.Id], ct).ConfigureAwait(false))!.Outcome, "unknown");
                    PushRecord youngAfter = (await relay.Relay.Context.Database.Pushes.ReadAsync(pushIds[young.Id], ct).ConfigureAwait(false))!;
                    Check.True(youngAfter.Outcome == PushOutcomeEnum.Accepted && youngAfter.ReceiptCheckedUtc == null, "young push without a receipt waits");
                    Check.True(!(await relay.Relay.Context.Database.Devices.ReadAsync(late.Id, ct).ConfigureAwait(false))!.Active, "device gone by receipt is inactive");

                    Check.Equal(0, await relay.Relay.Context.Receipts.RunOnceAsync(ct).ConfigureAwait(false), "nothing more to settle");
                    int receiptRequests = relay.Expo.ReceiptRequests;
                    relay.Expo.NextStatus = 500;
                    Check.Equal(0, await relay.Relay.Context.Receipts.RunOnceAsync(ct).ConfigureAwait(false), "a failed receipts request settles nothing");
                    Check.Equal(receiptRequests + 1, relay.Expo.ReceiptRequests, "asked once");
                }
                finally
                {
                    await relay.DisposeAsync().ConfigureAwait(false);
                }
            }

            {
                RelayFixture relay = await RelayFixture.StartAsync(s => s.Expo.ReceiptDelaySeconds = 3600, RelayFixture.ExpoToken, ct).ConfigureAwait(false);
                try
                {
                    ServerRegisterResponse keys = await relay.RegisterAsync("Home", ct).ConfigureAwait(false);
                    RelayDevice ok = await RelayDeviceSuite.AddDeviceAsync(relay, keys, "ExponentPushToken[ok]", ct).ConfigureAwait(false);
                    await SendAsync(relay, keys, new string[] { ok.Id }, ct).ConfigureAwait(false);
                    Check.Equal(0, await relay.Relay.Context.Receipts.RunOnceAsync(ct).ConfigureAwait(false), "receipts wait for the delay");
                    Check.Equal(0, relay.Expo.ReceiptRequests, "Expo not asked yet");
                }
                finally
                {
                    await relay.DisposeAsync().ConfigureAwait(false);
                }
            }
        }

        private static async Task LimitsAsync(CancellationToken ct)
        {
            {
                RelayFixture relay = await RelayFixture.StartAsync(s => { s.Limits.PushesPerDevicePerHour = 2; s.Limits.PushesPerServerPerHour = 5; }, RelayFixture.ExpoToken, ct).ConfigureAwait(false);
                try
                {
                    ServerRegisterResponse keys = await relay.RegisterAsync("Home", ct).ConfigureAwait(false);
                    RelayDevice a = await RelayDeviceSuite.AddDeviceAsync(relay, keys, "ExponentPushToken[a]", ct).ConfigureAwait(false);
                    RelayDevice b = await RelayDeviceSuite.AddDeviceAsync(relay, keys, "ExponentPushToken[b]", ct).ConfigureAwait(false);
                    RelayDevice c = await RelayDeviceSuite.AddDeviceAsync(relay, keys, "ExponentPushToken[c]", ct).ConfigureAwait(false);

                    await SendAsync(relay, keys, new string[] { a.Id }, ct).ConfigureAwait(false);
                    await SendAsync(relay, keys, new string[] { a.Id }, ct).ConfigureAwait(false);
                    NotificationResponse third = await SendAsync(relay, keys, new string[] { a.Id, b.Id }, ct).ConfigureAwait(false);
                    Dictionary<string, NotificationResult> byId = third.Results.ToDictionary(r => r.DeviceId);
                    Check.Equal("RateLimited", byId[a.Id].Outcome.ToString(), "device limit");
                    Check.Equal("DeviceLimit", byId[a.Id].Reason, "device limit reason");
                    Check.Equal("Accepted", byId[b.Id].Outcome.ToString(), "other device still sent");

                    // Three pushes counted so far (the refused one does not count); two more fit.
                    NotificationResponse fourth = await SendAsync(relay, keys, new string[] { b.Id, c.Id }, ct).ConfigureAwait(false);
                    Check.Equal(2, fourth.AcceptedCount, "up to the server limit");

                    using (HttpResponseMessage refused = await relay.SignedAsync(keys, HttpMethod.Post, "/v1.0/notifications", AlertBody(new string[] { c.Id }), ct).ConfigureAwait(false))
                    {
                        Check.Equal(429, (int)refused.StatusCode, "server limit");
                        Check.True(refused.Headers.RetryAfter?.Delta != null, "Retry-After");
                    }

                    Check.Equal(5, await relay.Relay.Context.Notifications.SeedLimitsAsync(ct).ConfigureAwait(false), "five pushes reached Expo in the last hour");
                    await RelayFixture.StatusAsync(await relay.SignedAsync(keys, HttpMethod.Post, "/v1.0/notifications", AlertBody(new string[] { c.Id }), ct).ConfigureAwait(false), 429, "limit holds after counting again").ConfigureAwait(false);
                }
                finally
                {
                    await relay.DisposeAsync().ConfigureAwait(false);
                }
            }
        }

        private static async Task ValidationAsync(CancellationToken ct)
        {
            {
                RelayFixture relay = await RelayFixture.StartAsync(s => s.Limits.MaxBatch = 3, RelayFixture.ExpoToken, ct).ConfigureAwait(false);
                try
                {
                    ServerRegisterResponse keys = await relay.RegisterAsync("Home", ct).ConfigureAwait(false);
                    RelayDevice device = await RelayDeviceSuite.AddDeviceAsync(relay, keys, "ExponentPushToken[ok]", ct).ConfigureAwait(false);
                    string[] one = new string[] { device.Id };
                    List<string> bodies = new List<string>
                    {
                        AlertBody(new string[0]),
                        AlertBody(new string[] { "a", "b", "c", "d" }),
                        AlertBody(one, ""),
                        AlertBody(one, new string('t', 65)),
                        AlertBody(one, "Motion", new string('b', 179)),
                        AlertBody(one).Replace("\"TimeToLiveSeconds\":600", "\"TimeToLiveSeconds\":3601"),
                        AlertBody(one).Replace("evt_123", "evt 123"),
                        AlertBody(one).Replace("cam_456", new string('c', 65)),
                        "{\"DeviceIds\":[\"" + device.Id + "\"]}",
                        "[]"
                    };

                    int i = 0;
                    foreach (string body in bodies)
                    {
                        await RelayFixture.StatusAsync(await relay.SignedAsync(keys, HttpMethod.Post, "/v1.0/notifications", body, ct).ConfigureAwait(false), 400, "bad alert " + i).ConfigureAwait(false);
                        i++;
                    }

                    Check.Equal(0, relay.Expo.SendRequests, "nothing sent");
                    NotificationResponse longest = await SendAsync(relay, keys, one, ct, new string('t', 64), new string('b', 178)).ConfigureAwait(false);
                    Check.Equal("Accepted", longest.Results[0].Outcome.ToString(), "longest allowed text");
                    NotificationResponse noBody = await SendAsync(relay, keys, one, ct, "Camera offline", null).ConfigureAwait(false);
                    Check.Equal("Accepted", noBody.Results[0].Outcome.ToString(), "no body");
                }
                finally
                {
                    await relay.DisposeAsync().ConfigureAwait(false);
                }
            }
        }

        private static async Task TextNeverStoredAsync(CancellationToken ct)
        {
            string title = "TitleMarker" + Guid.NewGuid().ToString("N").Substring(0, 12);
            string body = "BodyMarker" + Guid.NewGuid().ToString("N").Substring(0, 12);
            {
                RelayFixture relay = await RelayFixture.StartAsync(s => s.RequestHistory.Enable = true, RelayFixture.ExpoToken, ct).ConfigureAwait(false);
                try
                {
                    ServerRegisterResponse keys = await relay.RegisterAsync("Home", ct).ConfigureAwait(false);
                    RelayDevice ok = await RelayDeviceSuite.AddDeviceAsync(relay, keys, "ExponentPushToken[ok]", ct).ConfigureAwait(false);
                    RelayDevice gone = await RelayDeviceSuite.AddDeviceAsync(relay, keys, "ExponentPushToken[Gone]", ct).ConfigureAwait(false);
                    RelayDevice creds = await RelayDeviceSuite.AddDeviceAsync(relay, keys, "ExponentPushToken[Creds]", ct).ConfigureAwait(false);
                    await SendAsync(relay, keys, new string[] { ok.Id, gone.Id, creds.Id }, ct, title, body).ConfigureAwait(false);
                    relay.Expo.NextStatus = 500;
                    await SendAsync(relay, keys, new string[] { ok.Id }, ct, title, body).ConfigureAwait(false);
                    await RelayFixture.StatusAsync(await relay.SignedAsync(keys, HttpMethod.Post, "/v1.0/notifications", AlertBody(new string[] { ok.Id }, title + new string('x', 64), body), ct).ConfigureAwait(false), 400, "refused alert").ConfigureAwait(false);
                    await relay.Relay.Context.Receipts.RunOnceAsync(ct).ConfigureAwait(false);

                    Check.True(relay.Expo.Messages.Any(m => m.Contains(title, StringComparison.Ordinal)), "Expo got the title");
                    await relay.FlushAuditAsync().ConfigureAwait(false);
                    Check.True(await relay.Relay.FlushRequestHistoryAsync(5000, ct).ConfigureAwait(false), "request history written");
                    EnumerationResult<RequestHistoryEntry> history = await relay.Relay.Context.Database.RequestHistory.EnumerateAsync(new RequestHistoryQuery(), ct).ConfigureAwait(false);
                    Check.True(history.TotalRecords > 0, "requests captured");
                    Check.True(history.Objects.Where(h => h.Path == "/v1.0/servers").All(h => h.ResponseBody == null), "registration answers with secrets not captured");

                    Check.True(DirectoryContains(relay.Directory, keys.ServerId) && DirectoryContains(relay.Directory, ok.Id), "the scan finds what is stored");
                    Check.True(!DirectoryContains(relay.Directory, title), "title in no file");
                    Check.True(!DirectoryContains(relay.Directory, body), "body in no file");
                    Check.True(!DirectoryContains(relay.Directory, keys.SecretKey), "secret key in no file");
                }
                finally
                {
                    await relay.DisposeAsync().ConfigureAwait(false);
                }
            }
        }

        private static int IndexOf(byte[] haystack, byte[] needle)
        {
            for (int i = 0; i <= haystack.Length - needle.Length; i++)
            {
                int j = 0;
                while (j < needle.Length && haystack[i + j] == needle[j]) j++;
                if (j == needle.Length) return i;
            }

            return -1;
        }
    }
}

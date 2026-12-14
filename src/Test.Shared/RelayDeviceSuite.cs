namespace Test.Shared
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Net.Http;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Wink.Relay.Core.Models;
    using Wink.Relay.Core.Requests;
    using Wink.Relay.Core.Responses;

    /// <summary>
    /// Relay device registration, listing, paging, isolation between servers, the device limit, and token storage.
    /// </summary>
    public static class RelayDeviceSuite
    {
        private const string _Id = "RelayDevice";

        /// <summary>
        /// Build the suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Create()
        {
            return new TestSuiteDescriptor(_Id, "Relay devices", new TestCaseDescriptor[]
            {
                new TestCaseDescriptor(_Id, "Register", "A token registers once, again returns the same device, and bad tokens are refused", RegisterAsync),
                new TestCaseDescriptor(_Id, "TokenStorage", "Push tokens are stored encrypted and never returned", TokenStorageAsync),
                new TestCaseDescriptor(_Id, "Isolation", "A server sees and deletes only its own devices", IsolationAsync),
                new TestCaseDescriptor(_Id, "Paging", "Device lists page with skip and continuation tokens, on GET and POST, with filters", PagingAsync),
                new TestCaseDescriptor(_Id, "Limit", "The device limit answers 409, and a gone device makes room", LimitAsync)
            });
        }

        /// <summary>
        /// Body of a device registration.
        /// </summary>
        /// <param name="token">Expo push token.</param>
        /// <param name="platform">Platform.</param>
        /// <returns>JSON.</returns>
        public static string DeviceBody(string token, string platform = "Ios")
        {
            return "{\"Platform\":\"" + platform + "\",\"Token\":\"" + token + "\"}";
        }

        /// <summary>
        /// Register a device and return it.
        /// </summary>
        /// <param name="relay">Relay.</param>
        /// <param name="keys">Server keys.</param>
        /// <param name="token">Expo push token.</param>
        /// <param name="ct">Cancellation token.</param>
        /// <returns>Device.</returns>
        public static async Task<RelayDevice> AddDeviceAsync(RelayFixture relay, ServerRegisterResponse keys, string token, CancellationToken ct)
        {
            return await RelayFixture.ReadAsync<RelayDevice>(await relay.SignedAsync(keys, HttpMethod.Post, "/v1.0/devices", DeviceBody(token), ct).ConfigureAwait(false), 201, "register " + token).ConfigureAwait(false);
        }

        private static async Task RegisterAsync(CancellationToken ct)
        {
            {
                RelayFixture relay = await RelayFixture.StartAsync(null, RelayFixture.ExpoToken, ct).ConfigureAwait(false);
                try
                {
                    ServerRegisterResponse keys = await relay.RegisterAsync("Home", ct).ConfigureAwait(false);
                    RelayDevice first = await RelayFixture.ReadAsync<RelayDevice>(await relay.SignedAsync(keys, HttpMethod.Post, "/v1.0/devices", DeviceBody("ExponentPushToken[phone-one]", "Android"), ct).ConfigureAwait(false), 201, "new device").ConfigureAwait(false);
                    Check.Equal(keys.ServerId, first.ServerId, "owner");
                    Check.Equal("Android", first.Platform.ToString(), "platform");
                    RelayDevice again = await RelayFixture.ReadAsync<RelayDevice>(await relay.SignedAsync(keys, HttpMethod.Post, "/v1.0/devices", DeviceBody("ExponentPushToken[phone-one]", "Android"), ct).ConfigureAwait(false), 200, "same token").ConfigureAwait(false);
                    Check.Equal(first.Id, again.Id, "same device");
                    await RelayFixture.StatusAsync(await relay.SignedAsync(keys, HttpMethod.Post, "/v1.0/devices", DeviceBody("ExpoPushToken[phone-two]"), ct).ConfigureAwait(false), 201, "ExpoPushToken form").ConfigureAwait(false);

                    foreach (string bad in new string[] { "", "not-a-token", "ExponentPushToken[]", "ExponentPushToken[a b]", "ExponentPushToken[" + new string('a', 250) + "]", "fcm:abcdef" })
                    {
                        await RelayFixture.ErrorAsync(await relay.SignedAsync(keys, HttpMethod.Post, "/v1.0/devices", DeviceBody(bad), ct).ConfigureAwait(false), 400, "BadRequest", "token '" + bad + "'").ConfigureAwait(false);
                    }

                    await RelayFixture.ErrorAsync(await relay.SignedAsync(keys, HttpMethod.Post, "/v1.0/devices", "{\"Platform\":\"Windows\",\"Token\":\"ExponentPushToken[x]\"}", ct).ConfigureAwait(false), 400, null, "platform").ConfigureAwait(false);
                    await RelayFixture.StatusAsync(await relay.SignedAsync(keys, HttpMethod.Delete, "/v1.0/devices/" + first.Id, null, ct).ConfigureAwait(false), 204, "delete").ConfigureAwait(false);
                    await RelayFixture.ErrorAsync(await relay.SignedAsync(keys, HttpMethod.Delete, "/v1.0/devices/" + first.Id, null, ct).ConfigureAwait(false), 404, "NotFound", "delete again").ConfigureAwait(false);
                }
                finally
                {
                    await relay.DisposeAsync().ConfigureAwait(false);
                }
            }
        }

        private static async Task TokenStorageAsync(CancellationToken ct)
        {
            {
                RelayFixture relay = await RelayFixture.StartAsync(null, RelayFixture.ExpoToken, ct).ConfigureAwait(false);
                try
                {
                    ServerRegisterResponse keys = await relay.RegisterAsync("Home", ct).ConfigureAwait(false);
                    string token = "ExponentPushToken[SecretPhoneToken42]";
                    using (HttpResponseMessage response = await relay.SignedAsync(keys, HttpMethod.Post, "/v1.0/devices", DeviceBody(token), ct).ConfigureAwait(false))
                    {
                        string text = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                        Check.True(!text.Contains("SecretPhoneToken42", StringComparison.Ordinal), "registration answer has no token");
                    }

                    using (HttpResponseMessage list = await relay.SignedAsync(keys, HttpMethod.Get, "/v1.0/devices", null, ct).ConfigureAwait(false))
                    {
                        Check.True(!(await list.Content.ReadAsStringAsync(ct).ConfigureAwait(false)).Contains("SecretPhoneToken42", StringComparison.Ordinal), "list has no token");
                    }

                    Check.True(!RelayPushSuite.DirectoryContains(relay.Directory, "SecretPhoneToken42"), "token not stored in plain text");
                }
                finally
                {
                    await relay.DisposeAsync().ConfigureAwait(false);
                }
            }
        }

        private static async Task IsolationAsync(CancellationToken ct)
        {
            {
                RelayFixture relay = await RelayFixture.StartAsync(null, RelayFixture.ExpoToken, ct).ConfigureAwait(false);
                try
                {
                    ServerRegisterResponse a = await relay.RegisterAsync("A", ct).ConfigureAwait(false);
                    ServerRegisterResponse b = await relay.RegisterAsync("B", ct).ConfigureAwait(false);
                    RelayDevice deviceA = await AddDeviceAsync(relay, a, "ExponentPushToken[shared-token]", ct).ConfigureAwait(false);
                    RelayDevice deviceB = await AddDeviceAsync(relay, b, "ExponentPushToken[shared-token]", ct).ConfigureAwait(false);
                    Check.True(deviceA.Id != deviceB.Id, "the same token is a separate device per server");

                    EnumerationResult<RelayDevice> listB = await RelayFixture.ReadAsync<EnumerationResult<RelayDevice>>(await relay.SignedAsync(b, HttpMethod.Get, "/v1.0/devices", null, ct).ConfigureAwait(false), 200, "list B").ConfigureAwait(false);
                    Check.Equal(1L, listB.TotalRecords, "B sees one device");
                    Check.Equal(deviceB.Id, listB.Objects[0].Id, "B sees its own device");
                    await RelayFixture.ErrorAsync(await relay.SignedAsync(b, HttpMethod.Delete, "/v1.0/devices/" + deviceA.Id, null, ct).ConfigureAwait(false), 404, "NotFound", "B deletes A's device").ConfigureAwait(false);

                    NotificationResponse sent = await RelayFixture.ReadAsync<NotificationResponse>(await relay.SignedAsync(b, HttpMethod.Post, "/v1.0/notifications", RelayPushSuite.AlertBody(new string[] { deviceA.Id }), ct).ConfigureAwait(false), 200, "B alerts A's device").ConfigureAwait(false);
                    Check.Equal("NotFound", sent.Results[0].Outcome.ToString(), "not B's device");
                    Check.Equal(0, relay.Expo.SendRequests, "nothing sent");

                    EnumerationResult<RelayDevice> body = await RelayFixture.ReadAsync<EnumerationResult<RelayDevice>>(await relay.SignedAsync(b, HttpMethod.Post, "/v1.0/devices/enumerate", "{\"ServerId\":\"" + a.ServerId + "\"}", ct).ConfigureAwait(false), 200, "enumerate with another server's identifier").ConfigureAwait(false);
                    Check.True(body.Objects.All(d => d.ServerId == b.ServerId), "the body cannot pick another server");
                }
                finally
                {
                    await relay.DisposeAsync().ConfigureAwait(false);
                }
            }
        }

        private static async Task PagingAsync(CancellationToken ct)
        {
            {
                RelayFixture relay = await RelayFixture.StartAsync(null, RelayFixture.ExpoToken, ct).ConfigureAwait(false);
                try
                {
                    ServerRegisterResponse keys = await relay.RegisterAsync("Home", ct).ConfigureAwait(false);
                    List<string> ids = new List<string>();
                    for (int i = 0; i < 5; i++)
                    {
                        ids.Add((await AddDeviceAsync(relay, keys, "ExponentPushToken[page-" + i + "]", ct).ConfigureAwait(false)).Id);
                    }

                    HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
                    string? continuation = null;
                    int pages = 0;
                    do
                    {
                        string path = "/v1.0/devices?maxResults=2" + (continuation == null ? String.Empty : "&continuationToken=" + Uri.EscapeDataString(continuation));
                        EnumerationResult<RelayDevice> page = await RelayFixture.ReadAsync<EnumerationResult<RelayDevice>>(await relay.SignedAsync(keys, HttpMethod.Get, path, null, ct).ConfigureAwait(false), 200, "page " + pages).ConfigureAwait(false);
                        foreach (RelayDevice device in page.Objects) seen.Add(device.Id);
                        continuation = page.EndOfResults ? null : page.ContinuationToken;
                        pages++;
                    }
                    while (continuation != null && pages < 10);

                    Check.Equal(3, pages, "pages with continuation tokens");
                    Check.Equal(5, seen.Count, "every device once");

                    EnumerationResult<RelayDevice> skipped = await RelayFixture.ReadAsync<EnumerationResult<RelayDevice>>(await relay.SignedAsync(keys, HttpMethod.Post, "/v1.0/devices/enumerate", "{\"MaxResults\":2,\"Skip\":4}", ct).ConfigureAwait(false), 200, "skip").ConfigureAwait(false);
                    Check.Equal(1, skipped.Objects.Count, "last page with skip");
                    Check.True(skipped.EndOfResults, "end of results");

                    EnumerationResult<RelayDevice> ascending = await RelayFixture.ReadAsync<EnumerationResult<RelayDevice>>(await relay.SignedAsync(keys, HttpMethod.Get, "/v1.0/devices?ordering=CreatedAscending&maxResults=1", null, ct).ConfigureAwait(false), 200, "ascending").ConfigureAwait(false);
                    Check.Equal(ids[0], ascending.Objects[0].Id, "oldest first");

                    EnumerationResult<RelayDevice> android = await RelayFixture.ReadAsync<EnumerationResult<RelayDevice>>(await relay.SignedAsync(keys, HttpMethod.Get, "/v1.0/devices?platform=Android", null, ct).ConfigureAwait(false), 200, "platform filter").ConfigureAwait(false);
                    Check.Equal(0L, android.TotalRecords, "no Android devices");
                    await RelayFixture.ErrorAsync(await relay.SignedAsync(keys, HttpMethod.Get, "/v1.0/devices?maxResults=abc", null, ct).ConfigureAwait(false), 400, "BadRequest", "bad number").ConfigureAwait(false);
                }
                finally
                {
                    await relay.DisposeAsync().ConfigureAwait(false);
                }
            }
        }

        private static async Task LimitAsync(CancellationToken ct)
        {
            {
                RelayFixture relay = await RelayFixture.StartAsync(s => s.Limits.DevicesPerServer = 3, RelayFixture.ExpoToken, ct).ConfigureAwait(false);
                try
                {
                    ServerRegisterResponse keys = await relay.RegisterAsync("Home", ct).ConfigureAwait(false);
                    await AddDeviceAsync(relay, keys, "ExponentPushToken[limit-1]", ct).ConfigureAwait(false);
                    await AddDeviceAsync(relay, keys, "ExponentPushToken[limit-2]", ct).ConfigureAwait(false);
                    RelayDevice gone = await AddDeviceAsync(relay, keys, "ExponentPushToken[Gone-limit-3]", ct).ConfigureAwait(false);
                    await RelayFixture.ErrorAsync(await relay.SignedAsync(keys, HttpMethod.Post, "/v1.0/devices", DeviceBody("ExponentPushToken[limit-4]"), ct).ConfigureAwait(false), 409, "Conflict", "fourth device").ConfigureAwait(false);

                    NotificationResponse sent = await RelayFixture.ReadAsync<NotificationResponse>(await relay.SignedAsync(keys, HttpMethod.Post, "/v1.0/notifications", RelayPushSuite.AlertBody(new string[] { gone.Id }), ct).ConfigureAwait(false), 200, "alert").ConfigureAwait(false);
                    Check.Equal("Gone", sent.Results[0].Outcome.ToString(), "token gone");

                    await AddDeviceAsync(relay, keys, "ExponentPushToken[limit-4]", ct).ConfigureAwait(false);
                    Check.True(await relay.Relay.Context.Database.Devices.ReadAsync(gone.Id, ct).ConfigureAwait(false) == null, "the gone device made room");
                    Check.Equal(3L, await relay.Relay.Context.Database.Devices.CountAsync(new DeviceQuery { ServerId = keys.ServerId }, ct).ConfigureAwait(false), "still three");
                }
                finally
                {
                    await relay.DisposeAsync().ConfigureAwait(false);
                }
            }
        }
    }
}

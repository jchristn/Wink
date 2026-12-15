namespace Wink.Relay.Sdk.Test
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;

    /// <summary>
    /// Every client call against a relay in this process.
    /// </summary>
    public static class ClientSuite
    {
        private const string _Id = "SdkClient";

        /// <summary>
        /// Build the suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Create()
        {
            return new TestSuiteDescriptor(_Id, "SDK client", new TestCaseDescriptor[]
            {
                new TestCaseDescriptor(_Id, "RegisterAndSelf", "RegisterAsync keeps the keys, and GetSelfAsync reads the server", RegisterAndSelfAsync),
                new TestCaseDescriptor(_Id, "Devices", "RegisterDeviceAsync, EnumerateDevicesAsync, and DeleteDeviceAsync", DevicesAsync),
                new TestCaseDescriptor(_Id, "Paging", "Paging with skip and with continuation tokens", PagingAsync),
                new TestCaseDescriptor(_Id, "Send", "SendAsync returns one result per device", SendAsync),
                new TestCaseDescriptor(_Id, "Rotation", "RotateAsync switches the client to the new secret, and the old one works during the grace time", RotationAsync),
                new TestCaseDescriptor(_Id, "DeleteSelf", "DeleteSelfAsync removes the server and forgets the keys", DeleteSelfAsync),
                new TestCaseDescriptor(_Id, "SharedHttpClient", "A client given an HttpClient does not dispose it", SharedHttpClientAsync)
            });
        }

        private static async Task RegisterAndSelfAsync(CancellationToken ct)
        {
            {
                RelayHost host = await RelayHost.StartAsync(null, ct).ConfigureAwait(false);
                try
                {
                    using (RelayClient client = new RelayClient(host.BaseUrl + "/"))
                    {
                        RegisterServerResponse keys = await client.RegisterAsync("Home", "0.2.0", ct).ConfigureAwait(false);
                        Check.Equal(keys.AccessKey, client.AccessKey, "access key kept");
                        Check.Equal(keys.SecretKey, client.SecretKey, "secret key kept");
                        ServerSelf self = await client.GetSelfAsync(ct).ConfigureAwait(false);
                        Check.Equal(keys.ServerId, self.Id, "identifier");
                        Check.Equal("Home", self.Name, "name");
                        Check.Equal("0.2.0", self.Version, "version");
                        Check.True(self.Active, "active");

                        using (RelayClient stored = new RelayClient(host.BaseUrl, keys.AccessKey, keys.SecretKey))
                        {
                            Check.Equal(keys.ServerId, (await stored.GetSelfAsync(ct).ConfigureAwait(false)).Id, "client built from stored keys");
                        }

                        using (RelayClient empty = new RelayClient(host.BaseUrl))
                        {
                            bool refused = false;
                            try
                            {
                                await empty.GetSelfAsync(ct).ConfigureAwait(false);
                            }
                            catch (InvalidOperationException)
                            {
                                refused = true;
                            }

                            Check.True(refused, "signed call without keys");
                        }
                    }
                }
                finally
                {
                    await host.DisposeAsync().ConfigureAwait(false);
                }
            }
        }

        private static async Task DevicesAsync(CancellationToken ct)
        {
            {
                RelayHost host = await RelayHost.StartAsync(null, ct).ConfigureAwait(false);
                try
                {
                    using (RelayClient client = new RelayClient(host.BaseUrl))
                    {
                        await client.RegisterAsync("Home", null, ct).ConfigureAwait(false);
                        DeviceRegistration created = await client.RegisterDeviceAsync(PlatformEnum.Android, "ExponentPushToken[sdk-phone]", ct).ConfigureAwait(false);
                        Check.True(created.Created, "created");
                        Check.Equal(PlatformEnum.Android, created.Device.Platform, "platform");
                        DeviceRegistration again = await client.RegisterDeviceAsync(PlatformEnum.Android, "ExponentPushToken[sdk-phone]", ct).ConfigureAwait(false);
                        Check.True(!again.Created && again.Device.Id == created.Device.Id, "existing");

                        EnumerationResult<RelayDevice> list = await client.EnumerateDevicesAsync(null, ct).ConfigureAwait(false);
                        Check.Equal(1L, list.TotalRecords, "listed");
                        EnumerationResult<RelayDevice> filtered = await client.EnumerateDevicesAsync(new DeviceQuery { Platform = PlatformEnum.Ios, Active = true, Search = "a b/c", CreatedAfterUtc = DateTime.UtcNow.AddHours(-1) }, ct).ConfigureAwait(false);
                        Check.Equal(0L, filtered.TotalRecords, "filters signed and applied");

                        await client.DeleteDeviceAsync(created.Device.Id, ct).ConfigureAwait(false);
                        Check.Equal(0L, (await client.EnumerateDevicesAsync(null, ct).ConfigureAwait(false)).TotalRecords, "deleted");
                    }
                }
                finally
                {
                    await host.DisposeAsync().ConfigureAwait(false);
                }
            }
        }

        private static async Task PagingAsync(CancellationToken ct)
        {
            {
                RelayHost host = await RelayHost.StartAsync(null, ct).ConfigureAwait(false);
                try
                {
                    using (RelayClient client = new RelayClient(host.BaseUrl))
                    {
                        await client.RegisterAsync("Home", null, ct).ConfigureAwait(false);
                        for (int i = 0; i < 7; i++) await client.RegisterDeviceAsync(PlatformEnum.Ios, "ExponentPushToken[page-" + i + "]", ct).ConfigureAwait(false);

                        HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
                        DeviceQuery query = new DeviceQuery { MaxResults = 3 };
                        int pages = 0;
                        while (true)
                        {
                            EnumerationResult<RelayDevice> page = await client.EnumerateDevicesAsync(query, ct).ConfigureAwait(false);
                            foreach (RelayDevice device in page.Objects) seen.Add(device.Id);
                            pages++;
                            if (page.EndOfResults || pages > 10) break;
                            query.ContinuationToken = page.ContinuationToken;
                        }

                        Check.Equal(3, pages, "pages");
                        Check.Equal(7, seen.Count, "every device once");

                        EnumerationResult<RelayDevice> skipped = await client.EnumerateDevicesAsync(new DeviceQuery { MaxResults = 3, Skip = 6, Ordering = EnumerationOrderEnum.CreatedAscending }, ct).ConfigureAwait(false);
                        Check.Equal(1, skipped.Objects.Count, "skip");
                        Check.True(skipped.EndOfResults, "end");
                    }
                }
                finally
                {
                    await host.DisposeAsync().ConfigureAwait(false);
                }
            }
        }

        private static async Task SendAsync(CancellationToken ct)
        {
            {
                RelayHost host = await RelayHost.StartAsync(null, ct).ConfigureAwait(false);
                try
                {
                    using (RelayClient client = new RelayClient(host.BaseUrl))
                    {
                        await client.RegisterAsync("Home", null, ct).ConfigureAwait(false);
                        RelayDevice ok = (await client.RegisterDeviceAsync(PlatformEnum.Ios, "ExponentPushToken[ok]", ct).ConfigureAwait(false)).Device;
                        RelayDevice gone = (await client.RegisterDeviceAsync(PlatformEnum.Ios, "ExponentPushToken[Gone]", ct).ConfigureAwait(false)).Device;
                        NotificationRequest request = new NotificationRequest
                        {
                            DeviceIds = new List<string> { ok.Id, gone.Id, "rdv_missing" },
                            Title = "Café door",
                            Body = "Motion at the café door",
                            Data = new NotificationData { EventId = "evt_1", CameraId = "cam_1", EventType = NotificationEventTypeEnum.Motion }
                        };

                        NotificationResponse response = await client.SendAsync(request, ct).ConfigureAwait(false);
                        Dictionary<string, NotificationResult> byId = response.Results.ToDictionary(r => r.DeviceId);
                        Check.Equal(NotificationOutcomeEnum.Accepted, byId[ok.Id].Outcome, "accepted");
                        Check.Equal(NotificationOutcomeEnum.Gone, byId[gone.Id].Outcome, "gone");
                        Check.Equal(NotificationOutcomeEnum.NotFound, byId["rdv_missing"].Outcome, "not found");
                        Check.Equal(1, response.AcceptedCount, "accepted count");
                        Check.True(host.Expo.Messages.Any(m => m.Contains("Café door", StringComparison.Ordinal)), "text with accents reached Expo");
                    }
                }
                finally
                {
                    await host.DisposeAsync().ConfigureAwait(false);
                }
            }
        }

        private static async Task RotationAsync(CancellationToken ct)
        {
            {
                RelayHost host = await RelayHost.StartAsync(null, ct).ConfigureAwait(false);
                try
                {
                    using (RelayClient client = new RelayClient(host.BaseUrl))
                    {
                        RegisterServerResponse keys = await client.RegisterAsync("Home", null, ct).ConfigureAwait(false);
                        RotateResponse rotated = await client.RotateAsync(ct).ConfigureAwait(false);
                        Check.Equal(rotated.SecretKey, client.SecretKey, "client uses the new secret");
                        Check.True(rotated.SecretKey != keys.SecretKey, "new secret");
                        await client.GetSelfAsync(ct).ConfigureAwait(false);
                        using (RelayClient old = new RelayClient(host.BaseUrl, keys.AccessKey, keys.SecretKey))
                        {
                            ServerSelf self = await old.GetSelfAsync(ct).ConfigureAwait(false);
                            Check.True(self.PreviousSecretExpiresUtc != null, "grace time reported");
                        }
                    }
                }
                finally
                {
                    await host.DisposeAsync().ConfigureAwait(false);
                }
            }
        }

        private static async Task DeleteSelfAsync(CancellationToken ct)
        {
            {
                RelayHost host = await RelayHost.StartAsync(null, ct).ConfigureAwait(false);
                try
                {
                    using (RelayClient client = new RelayClient(host.BaseUrl))
                    {
                        RegisterServerResponse keys = await client.RegisterAsync("Home", null, ct).ConfigureAwait(false);
                        await client.DeleteSelfAsync(ct).ConfigureAwait(false);
                        Check.True(client.AccessKey == null && client.SecretKey == null, "keys forgotten");
                        using (RelayClient stale = new RelayClient(host.BaseUrl, keys.AccessKey, keys.SecretKey))
                        {
                            await Check.FailsAsync(() => stale.GetSelfAsync(ct), 401, "AuthenticationFailed", "deleted server").ConfigureAwait(false);
                        }
                    }
                }
                finally
                {
                    await host.DisposeAsync().ConfigureAwait(false);
                }
            }
        }

        private static async Task SharedHttpClientAsync(CancellationToken ct)
        {
            {
                RelayHost host = await RelayHost.StartAsync(null, ct).ConfigureAwait(false);
                try
                {
                    using (HttpClient http = new HttpClient())
                    {
                        using (RelayClient client = new RelayClient(host.BaseUrl, http))
                        {
                            await client.RegisterAsync("Home", null, ct).ConfigureAwait(false);
                        }

                        using (HttpResponseMessage health = await http.GetAsync(host.BaseUrl + "/v1.0/api/health", ct).ConfigureAwait(false))
                        {
                            Check.Equal(200, (int)health.StatusCode, "shared client still usable");
                        }
                    }
                }
                finally
                {
                    await host.DisposeAsync().ConfigureAwait(false);
                }
            }
        }
    }
}

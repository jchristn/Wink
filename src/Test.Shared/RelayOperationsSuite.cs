namespace Test.Shared
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Wink.Relay.Core.Enums;
    using Wink.Relay.Core.Models;
    using Wink.Relay.Core.Requests;
    using Wink.Relay.Core.Responses;
    using Wink.Relay.Core.Settings;
    using Wink.Relay.Server;

    /// <summary>
    /// Relay health, OpenAPI, the publisher's routes, settings, request history, and housekeeping.
    /// </summary>
    public static class RelayOperationsSuite
    {
        private const string _Id = "RelayOperations";

        /// <summary>
        /// Build the suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Create()
        {
            return new TestSuiteDescriptor(_Id, "Relay operations", new TestCaseDescriptor[]
            {
                new TestCaseDescriptor(_Id, "Health", "Health, HEAD, OpenAPI, unknown routes, and CORS preflight", HealthAsync),
                new TestCaseDescriptor(_Id, "AdminServers", "The publisher lists, reads, pages, and deletes servers", AdminServersAsync),
                new TestCaseDescriptor(_Id, "AdminPushesAndAudit", "The publisher reads pushes and the audit trail, and deletes old audit records", AdminPushesAndAuditAsync),
                new TestCaseDescriptor(_Id, "Settings", "Settings are masked, changes are saved, and the first start writes a private file", SettingsAsync),
                new TestCaseDescriptor(_Id, "Environment", "Keys from the environment win and are never written to the file", EnvironmentAsync),
                new TestCaseDescriptor(_Id, "RequestHistory", "Request history is off by default and redacts signatures and bodies when on", RequestHistoryAsync),
                new TestCaseDescriptor(_Id, "Maintenance", "Housekeeping removes old pushes, audit records, and expired nonces", MaintenanceAsync)
            });
        }

        private static async Task HealthAsync(CancellationToken ct)
        {
            {
                RelayFixture relay = await RelayFixture.StartAsync(null, RelayFixture.ExpoToken, ct).ConfigureAwait(false);
                try
                {
                    HealthResponse health = await RelayFixture.ReadAsync<HealthResponse>(await relay.SendAsync(HttpMethod.Get, "/v1.0/api/health", null, null, null, ct).ConfigureAwait(false), 200, "health").ConfigureAwait(false);
                    Check.Equal("Healthy", health.Status, "status");
                    await RelayFixture.StatusAsync(await relay.SendAsync(HttpMethod.Get, "/", null, null, null, ct).ConfigureAwait(false), 200, "root").ConfigureAwait(false);
                    await RelayFixture.StatusAsync(await relay.SendAsync(HttpMethod.Head, "/", null, null, null, ct).ConfigureAwait(false), 200, "head").ConfigureAwait(false);

                    using (HttpResponseMessage openApi = await relay.SendAsync(HttpMethod.Get, "/openapi.json", null, null, null, ct).ConfigureAwait(false))
                    {
                        string text = await openApi.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                        Check.Equal(200, (int)openApi.StatusCode, "OpenAPI");
                        foreach (string path in new string[] { "/v1.0/servers", "/v1.0/devices", "/v1.0/notifications", "/api/v1/servers", "/api/v1/pushes", "/api/v1/audit", "/v1.0/settings" })
                            Check.True(text.Contains("\"" + path, StringComparison.Ordinal), "OpenAPI lists " + path);
                    }

                    Check.True(relay.Relay.Routes.Count >= 30, "routes registered");
                    await RelayFixture.StatusAsync(await relay.SendAsync(HttpMethod.Get, "/v1.0/nothing", null, Wink.Relay.Core.Constants.AdminKeyHeader, RelayFixture.AdminKey, ct).ConfigureAwait(false), 404, "unknown route").ConfigureAwait(false);

                    using (HttpResponseMessage preflight = await relay.SendAsync(HttpMethod.Options, "/v1.0/notifications", null, "Origin", "https://example.com", ct).ConfigureAwait(false))
                    {
                        Check.Equal(204, (int)preflight.StatusCode, "preflight");
                        Check.True(!preflight.Headers.Contains("Access-Control-Allow-Origin"), "no CORS grant");
                    }

                    using (HttpResponseMessage withId = await relay.SendAsync(HttpMethod.Get, "/v1.0/api/health", null, "x-request-id", "my-request-1", ct).ConfigureAwait(false))
                    {
                        Check.Equal("my-request-1", withId.Headers.GetValues("x-request-id").First(), "request identifier echoed");
                    }
                }
                finally
                {
                    await relay.DisposeAsync().ConfigureAwait(false);
                }
            }
        }

        private static async Task AdminServersAsync(CancellationToken ct)
        {
            {
                RelayFixture relay = await RelayFixture.StartAsync(null, RelayFixture.ExpoToken, ct).ConfigureAwait(false);
                try
                {
                    List<ServerRegisterResponse> servers = new List<ServerRegisterResponse>();
                    for (int i = 0; i < 3; i++) servers.Add(await relay.RegisterAsync("Home " + i, ct).ConfigureAwait(false));
                    RelayDevice device = await RelayDeviceSuite.AddDeviceAsync(relay, servers[0], "ExponentPushToken[admin]", ct).ConfigureAwait(false);
                    await RelayFixture.StatusAsync(await relay.SignedAsync(servers[0], HttpMethod.Post, "/v1.0/notifications", RelayPushSuite.AlertBody(new string[] { device.Id }), ct).ConfigureAwait(false), 200, "send").ConfigureAwait(false);

                    EnumerationResult<RegisteredServer> page = await RelayFixture.ReadAsync<EnumerationResult<RegisteredServer>>(await relay.AdminAsync(HttpMethod.Get, "/api/v1/servers?maxResults=2", null, ct).ConfigureAwait(false), 200, "list").ConfigureAwait(false);
                    Check.Equal(3L, page.TotalRecords, "total");
                    Check.Equal(2, page.Objects.Count, "page size");
                    EnumerationResult<RegisteredServer> next = await RelayFixture.ReadAsync<EnumerationResult<RegisteredServer>>(await relay.AdminAsync(HttpMethod.Post, "/api/v1/servers/enumerate", "{\"MaxResults\":2,\"ContinuationToken\":\"" + page.ContinuationToken + "\"}", ct).ConfigureAwait(false), 200, "next page").ConfigureAwait(false);
                    Check.Equal(1, next.Objects.Count, "second page");
                    EnumerationResult<RegisteredServer> search = await RelayFixture.ReadAsync<EnumerationResult<RegisteredServer>>(await relay.AdminAsync(HttpMethod.Get, "/api/v1/servers?search=Home%201", null, ct).ConfigureAwait(false), 200, "search").ConfigureAwait(false);
                    Check.Equal(1L, search.TotalRecords, "search by name");

                    using (HttpResponseMessage raw = await relay.AdminAsync(HttpMethod.Get, "/api/v1/servers", null, ct).ConfigureAwait(false))
                    {
                        string text = await raw.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                        Check.True(servers.All(s => !text.Contains(s.SecretKey, StringComparison.Ordinal)), "no secrets in the list");
                    }

                    ServerDetails details = await RelayFixture.ReadAsync<ServerDetails>(await relay.AdminAsync(HttpMethod.Get, "/api/v1/servers/" + servers[0].ServerId, null, ct).ConfigureAwait(false), 200, "details").ConfigureAwait(false);
                    Check.Equal(1L, details.DeviceCount, "device count");
                    Check.Equal(1L, details.PushesLastHour, "pushes last hour");
                    Check.True(details.Server.LastUsedUtc != null, "last used");
                    await RelayFixture.ErrorAsync(await relay.AdminAsync(HttpMethod.Get, "/api/v1/servers/srv_missing", null, ct).ConfigureAwait(false), 404, "NotFound", "missing server").ConfigureAwait(false);

                    await RelayFixture.StatusAsync(await relay.AdminAsync(HttpMethod.Delete, "/api/v1/servers/" + servers[0].ServerId, null, ct).ConfigureAwait(false), 204, "delete").ConfigureAwait(false);
                    Check.True(await relay.Relay.Context.Database.Devices.ReadAsync(device.Id, ct).ConfigureAwait(false) == null, "devices deleted");
                    await RelayFixture.StatusAsync(await relay.SignedAsync(servers[0], HttpMethod.Get, "/v1.0/servers/self", null, ct).ConfigureAwait(false), 401, "deleted server's keys").ConfigureAwait(false);
                }
                finally
                {
                    await relay.DisposeAsync().ConfigureAwait(false);
                }
            }
        }

        private static async Task AdminPushesAndAuditAsync(CancellationToken ct)
        {
            {
                RelayFixture relay = await RelayFixture.StartAsync(null, RelayFixture.ExpoToken, ct).ConfigureAwait(false);
                try
                {
                    ServerRegisterResponse keys = await relay.RegisterAsync("Home", ct).ConfigureAwait(false);
                    RelayDevice ok = await RelayDeviceSuite.AddDeviceAsync(relay, keys, "ExponentPushToken[ok]", ct).ConfigureAwait(false);
                    RelayDevice gone = await RelayDeviceSuite.AddDeviceAsync(relay, keys, "ExponentPushToken[Gone]", ct).ConfigureAwait(false);
                    await RelayFixture.StatusAsync(await relay.SignedAsync(keys, HttpMethod.Post, "/v1.0/notifications", RelayPushSuite.AlertBody(new string[] { ok.Id, gone.Id }), ct).ConfigureAwait(false), 200, "send").ConfigureAwait(false);

                    EnumerationResult<PushRecord> pushes = await RelayFixture.ReadAsync<EnumerationResult<PushRecord>>(await relay.AdminAsync(HttpMethod.Get, "/api/v1/pushes?serverId=" + keys.ServerId, null, ct).ConfigureAwait(false), 200, "pushes").ConfigureAwait(false);
                    Check.Equal(2L, pushes.TotalRecords, "two pushes");
                    EnumerationResult<PushRecord> goneOnly = await RelayFixture.ReadAsync<EnumerationResult<PushRecord>>(await relay.AdminAsync(HttpMethod.Post, "/api/v1/pushes/enumerate", "{\"Outcome\":\"Gone\"}", ct).ConfigureAwait(false), 200, "gone pushes").ConfigureAwait(false);
                    Check.Equal(1L, goneOnly.TotalRecords, "outcome filter");
                    PushRecord one = await RelayFixture.ReadAsync<PushRecord>(await relay.AdminAsync(HttpMethod.Get, "/api/v1/pushes/" + goneOnly.Objects[0].Id, null, ct).ConfigureAwait(false), 200, "push").ConfigureAwait(false);
                    Check.Equal(gone.Id, one.DeviceId, "push device");

                    await relay.FlushAuditAsync().ConfigureAwait(false);
                    EnumerationResult<AuditRecord> audit = await RelayFixture.ReadAsync<EnumerationResult<AuditRecord>>(await relay.AdminAsync(HttpMethod.Get, "/api/v1/audit?eventType=ServerRegistered", null, ct).ConfigureAwait(false), 200, "audit").ConfigureAwait(false);
                    Check.Equal(1L, audit.TotalRecords, "registration audited");
                    Check.Equal(keys.ServerId, audit.Objects[0].ResourceId, "audit resource");
                    await RelayFixture.StatusAsync(await relay.AdminAsync(HttpMethod.Get, "/api/v1/audit/" + audit.Objects[0].Id, null, ct).ConfigureAwait(false), 200, "audit record").ConfigureAwait(false);

                    await RelayFixture.StatusAsync(await relay.AdminAsync(HttpMethod.Delete, "/api/v1/audit", null, ct).ConfigureAwait(false), 400, "delete without before").ConfigureAwait(false);
                    DeleteResult deleted = await RelayFixture.ReadAsync<DeleteResult>(await relay.AdminAsync(HttpMethod.Delete, "/api/v1/audit?before=" + Uri.EscapeDataString(DateTime.UtcNow.AddMinutes(1).ToString("o")), null, ct).ConfigureAwait(false), 200, "delete old").ConfigureAwait(false);
                    Check.True(deleted.DeletedCount >= 1, "records deleted");
                    await relay.FlushAuditAsync().ConfigureAwait(false);
                    Check.Equal(1L, await relay.Relay.Context.Database.AuditRecords.CountAsync(new AuditRecordQuery { EventType = AuditEventTypeEnum.AuditDeleted }, ct).ConfigureAwait(false), "deletion audited");
                }
                finally
                {
                    await relay.DisposeAsync().ConfigureAwait(false);
                }
            }
        }

        private static async Task SettingsAsync(CancellationToken ct)
        {
            {
                RelayFixture relay = await RelayFixture.StartAsync(null, RelayFixture.ExpoToken, ct).ConfigureAwait(false);
                try
                {
                    RelaySettingsResponse settings = await RelayFixture.ReadAsync<RelaySettingsResponse>(await relay.AdminAsync(HttpMethod.Get, "/v1.0/settings", null, ct).ConfigureAwait(false), 200, "get").ConfigureAwait(false);
                    Check.True(settings.Settings.Security.AdminKey != RelayFixture.AdminKey, "admin key masked");
                    Check.True(settings.Settings.Expo.AccessToken != RelayFixture.ExpoToken, "Expo token masked");
                    Check.True(settings.Settings.Security.EncryptionKey != relay.Settings.Settings.Security.EncryptionKey, "encryption key masked");

                    settings.Settings.Limits.PushesPerDevicePerHour = 7;
                    settings.Settings.Security.AdminKey = "changed-through-the-api";
                    RelaySettingsResponse saved = await RelayFixture.ReadAsync<RelaySettingsResponse>(await relay.AdminAsync(HttpMethod.Put, "/v1.0/settings", RelayFixture.Json(settings.Settings), ct).ConfigureAwait(false), 200, "put").ConfigureAwait(false);
                    Check.Equal(7, relay.Settings.Settings.Limits.PushesPerDevicePerHour, "limit changed");
                    Check.Equal(RelayFixture.ExpoToken, relay.Settings.Settings.Expo.AccessToken, "masked Expo token kept");
                    Check.Equal(RelayFixture.AdminKey, relay.Settings.Settings.Security.AdminKey, "admin key cannot change through the API");
                    Check.True(!saved.RestartRequired, "limits need no restart");

                    settings.Settings.Rest.Port = settings.Settings.Rest.Port + 1;
                    RelaySettingsResponse restart = await RelayFixture.ReadAsync<RelaySettingsResponse>(await relay.AdminAsync(HttpMethod.Put, "/v1.0/settings", RelayFixture.Json(settings.Settings), ct).ConfigureAwait(false), 200, "put port").ConfigureAwait(false);
                    Check.True(restart.RestartRequired, "port needs a restart");
                }
                finally
                {
                    await relay.DisposeAsync().ConfigureAwait(false);
                }
            }

            string file = Path.Combine(TestEnvironment.Root, "relay-settings-" + Guid.NewGuid().ToString("N") + ".json");
            RelaySettingsManager first = new RelaySettingsManager(file, name => null);
            Check.True(!String.IsNullOrEmpty(first.Settings.Security.EncryptionKey), "encryption key generated");
            Check.Equal(first.Settings.Security.EncryptionKey, new RelaySettingsManager(file, name => null).Settings.Security.EncryptionKey, "same key after a restart");
            Check.Equal(8900, first.Settings.Rest.Port, "default port");
            string complete = File.ReadAllText(file);
            File.WriteAllText(file, "{ \"Security\": { \"EncryptionKey\": \"" + first.Settings.Security.EncryptionKey + "\" }, \"Rest\": { \"Port\": 8911 } }");
            Check.Equal(8911, new RelaySettingsManager(file, name => null).Settings.Rest.Port, "value from an older file");
            string written = File.ReadAllText(file);
            Check.True(written.Contains("8911") && written.Split('\n').Length == complete.Split('\n').Length, "missing settings written to an older file");
            if (!OperatingSystem.IsWindows()) Check.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(file), "file mode");
        }

        private static async Task EnvironmentAsync(CancellationToken ct)
        {
            string file = Path.Combine(TestEnvironment.Root, "relay-settings-" + Guid.NewGuid().ToString("N") + ".json");
            Dictionary<string, string> environment = new Dictionary<string, string>
            {
                { RelaySettingsManager.EncryptionKeyVariable, "environment-encryption-key-0123456789" },
                { RelaySettingsManager.AdminKeyVariable, "environment-admin-key" },
                { RelaySettingsManager.ExpoAccessTokenVariable, "environment-expo-token" }
            };

            RelaySettingsManager manager = new RelaySettingsManager(file, name => environment.TryGetValue(name, out string? value) ? value : null);
            Check.Equal("environment-admin-key", manager.Settings.Security.AdminKey, "admin key from the environment");
            Check.Equal("environment-expo-token", manager.Settings.Expo.AccessToken, "Expo token from the environment");
            Check.Equal("environment-encryption-key-0123456789", manager.Settings.Security.EncryptionKey, "encryption key from the environment");
            await manager.UpdateAsync(manager.GetMasked().Settings, ct).ConfigureAwait(false);
            string text = File.ReadAllText(file);
            Check.True(!text.Contains("environment-", StringComparison.Ordinal), "environment values never written");
            Check.True(manager.GetMasked().Fields.Exists(f => f.Path == "Security.AdminKey" && f.OverriddenByEnvironment && f.Secret), "reported as overridden");
        }

        private static async Task RequestHistoryAsync(CancellationToken ct)
        {
            {
                RelayFixture relay = await RelayFixture.StartAsync(null, RelayFixture.ExpoToken, ct).ConfigureAwait(false);
                try
                {
                    ServerRegisterResponse keys = await relay.RegisterAsync("Home", ct).ConfigureAwait(false);
                    await RelayFixture.StatusAsync(await relay.SignedAsync(keys, HttpMethod.Get, "/v1.0/servers/self", null, ct).ConfigureAwait(false), 200, "self").ConfigureAwait(false);
                    await relay.Relay.FlushRequestHistoryAsync(5000, ct).ConfigureAwait(false);
                    Check.Equal(0L, await relay.Relay.Context.Database.RequestHistory.CountAsync(new RequestHistoryQuery(), ct).ConfigureAwait(false), "nothing captured by default");
                }
                finally
                {
                    await relay.DisposeAsync().ConfigureAwait(false);
                }
            }

            {
                RelayFixture relay = await RelayFixture.StartAsync(s => s.RequestHistory.Enable = true, RelayFixture.ExpoToken, ct).ConfigureAwait(false);
                try
                {
                    ServerRegisterResponse keys = await relay.RegisterAsync("Home", ct).ConfigureAwait(false);
                    await RelayDeviceSuite.AddDeviceAsync(relay, keys, "ExponentPushToken[HistoryToken]", ct).ConfigureAwait(false);
                    await RelayFixture.StatusAsync(await relay.SignedAsync(keys, HttpMethod.Get, "/v1.0/servers/self", null, ct).ConfigureAwait(false), 200, "self").ConfigureAwait(false);
                    await relay.Relay.FlushRequestHistoryAsync(5000, ct).ConfigureAwait(false);

                    EnumerationResult<RequestHistoryEntry> history = await RelayFixture.ReadAsync<EnumerationResult<RequestHistoryEntry>>(await relay.AdminAsync(HttpMethod.Get, "/v1.0/api/request-history", null, ct).ConfigureAwait(false), 200, "history").ConfigureAwait(false);
                    Check.True(history.TotalRecords >= 3, "captured");
                    RequestHistoryEntry device = history.Objects.First(h => h.Path == "/v1.0/devices");
                    RequestHistoryEntry full = await RelayFixture.ReadAsync<RequestHistoryEntry>(await relay.AdminAsync(HttpMethod.Get, "/v1.0/api/request-history/" + device.Id, null, ct).ConfigureAwait(false), 200, "entry").ConfigureAwait(false);
                    Check.True(full.RequestBody == null || !full.RequestBody.Contains("HistoryToken", StringComparison.Ordinal), "token redacted");
                    Check.True(full.RequestHeaders != null && full.RequestHeaders.TryGetValue("x-signature", out string? signature) && signature == "[redacted]", "signature redacted");
                    RequestHistoryEntry register = history.Objects.First(h => h.Path == "/v1.0/servers");
                    RequestHistoryEntry registerFull = await RelayFixture.ReadAsync<RequestHistoryEntry>(await relay.AdminAsync(HttpMethod.Get, "/v1.0/api/request-history/" + register.Id, null, ct).ConfigureAwait(false), 200, "registration entry").ConfigureAwait(false);
                    Check.True(registerFull.ResponseBody == null, "registration answer not captured");

                    await RelayFixture.StatusAsync(await relay.AdminAsync(HttpMethod.Get, "/v1.0/api/request-history/summary", null, ct).ConfigureAwait(false), 200, "summary").ConfigureAwait(false);
                    await RelayFixture.StatusAsync(await relay.AdminAsync(HttpMethod.Delete, "/v1.0/api/request-history/" + device.Id, null, ct).ConfigureAwait(false), 204, "delete one").ConfigureAwait(false);
                    DeleteResult all = await RelayFixture.ReadAsync<DeleteResult>(await relay.AdminAsync(HttpMethod.Delete, "/v1.0/api/request-history", null, ct).ConfigureAwait(false), 200, "delete all").ConfigureAwait(false);
                    Check.True(all.DeletedCount >= 1, "deleted");
                }
                finally
                {
                    await relay.DisposeAsync().ConfigureAwait(false);
                }
            }
        }

        private static async Task MaintenanceAsync(CancellationToken ct)
        {
            {
                RelayFixture relay = await RelayFixture.StartAsync(s => s.Retention.PushRetentionDays = 1, RelayFixture.ExpoToken, ct).ConfigureAwait(false);
                try
                {
                    ServerRegisterResponse keys = await relay.RegisterAsync("Home", ct).ConfigureAwait(false);
                    RelayDevice device = await RelayDeviceSuite.AddDeviceAsync(relay, keys, "ExponentPushToken[ok]", ct).ConfigureAwait(false);
                    NotificationResponse sent = await RelayFixture.ReadAsync<NotificationResponse>(await relay.SignedAsync(keys, HttpMethod.Post, "/v1.0/notifications", RelayPushSuite.AlertBody(new string[] { device.Id }), ct).ConfigureAwait(false), 200, "send").ConfigureAwait(false);
                    await RelayFixture.ReadAsync<NotificationResponse>(await relay.SignedAsync(keys, HttpMethod.Post, "/v1.0/notifications", RelayPushSuite.AlertBody(new string[] { device.Id }), ct).ConfigureAwait(false), 200, "send again").ConfigureAwait(false);

                    PushRecord old = (await relay.Relay.Context.Database.Pushes.ReadAsync(sent.Results[0].PushId!, ct).ConfigureAwait(false))!;
                    old.CreatedUtc = DateTime.UtcNow.AddDays(-2);
                    await relay.Relay.Context.Database.Pushes.UpdateAsync(old, ct).ConfigureAwait(false);

                    int removed = await relay.Relay.Maintenance.PruneAsync(ct).ConfigureAwait(false);
                    Check.True(removed >= 1, "pruned");
                    Check.True(await relay.Relay.Context.Database.Pushes.ReadAsync(old.Id, ct).ConfigureAwait(false) == null, "old push removed");
                    Check.Equal(1L, await relay.Relay.Context.Database.Pushes.CountAsync(new PushQuery(), ct).ConfigureAwait(false), "recent push kept");

                    bool added = await relay.Relay.Context.Database.Nonces.TryAddAsync("access_x", "nonce-expired-000000000000", DateTime.UtcNow.AddSeconds(-1), ct).ConfigureAwait(false);
                    Check.True(added, "nonce stored");
                    Check.True(await relay.Relay.Maintenance.SweepAsync(ct).ConfigureAwait(false) >= 1, "expired nonces removed");
                    Check.True(await relay.Relay.Context.Database.Nonces.TryAddAsync("access_x", "nonce-expired-000000000000", DateTime.UtcNow.AddMinutes(1), ct).ConfigureAwait(false), "nonce free again after it expired");
                }
                finally
                {
                    await relay.DisposeAsync().ConfigureAwait(false);
                }
            }
        }
    }
}

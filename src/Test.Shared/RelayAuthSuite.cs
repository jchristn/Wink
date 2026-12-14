namespace Test.Shared
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Net.Http;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Wink.Relay.Core;
    using Wink.Relay.Core.Enums;
    using Wink.Relay.Core.Models;
    using Wink.Relay.Core.Requests;
    using Wink.Relay.Core.Responses;

    /// <summary>
    /// Relay registration, request signing, replay and clock checks, lockout, the admin key, disabling, and rotation.
    /// </summary>
    public static class RelayAuthSuite
    {
        private const string _Id = "RelayAuth";

        /// <summary>
        /// Build the suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Create()
        {
            return new TestSuiteDescriptor(_Id, "Relay authentication", new TestCaseDescriptor[]
            {
                new TestCaseDescriptor(_Id, "Register", "Registration needs no key, returns keys once, and stores the secret encrypted", RegisterAsync),
                new TestCaseDescriptor(_Id, "Unsigned", "Unsigned requests, a raw secret key, and mixed schemes are refused", UnsignedAsync),
                new TestCaseDescriptor(_Id, "Tampering", "A wrong secret, a changed body, a changed path, or a changed query fails the signature", TamperingAsync),
                new TestCaseDescriptor(_Id, "CanonicalQuery", "Query order and encoding do not matter to the signature", CanonicalQueryAsync),
                new TestCaseDescriptor(_Id, "Replay", "A nonce works once, and a date outside the clock skew is refused", ReplayAsync),
                new TestCaseDescriptor(_Id, "Lockout", "Too many wrong signatures lock the access key out with 429 and an audit record", LockoutAsync),
                new TestCaseDescriptor(_Id, "RegistrationLimit", "Registrations are limited per address", RegistrationLimitAsync),
                new TestCaseDescriptor(_Id, "AdminKey", "The admin key works only on admin routes, signatures only on server routes, and admin use is audited", AdminKeyAsync),
                new TestCaseDescriptor(_Id, "Disabled", "A disabled server gets 401 ServerDisabled until it is enabled", DisabledAsync),
                new TestCaseDescriptor(_Id, "Rotation", "Rotation gives a new secret, and the previous one works only during the grace time", RotationAsync),
                new TestCaseDescriptor(_Id, "DeleteSelf", "A server can leave, after which its keys stop working", DeleteSelfAsync)
            });
        }

        private static async Task RegisterAsync(CancellationToken ct)
        {
            {
                RelayFixture relay = await RelayFixture.StartAsync(null, RelayFixture.ExpoToken, ct).ConfigureAwait(false);
                try
                {
                    ServerRegisterResponse keys = await relay.RegisterAsync("Home", ct).ConfigureAwait(false);
                    Check.True(keys.ServerId.StartsWith(Constants.ServerIdPrefix, StringComparison.Ordinal), "server identifier");
                    Check.True(keys.AccessKey.StartsWith(Constants.AccessKeyPrefix, StringComparison.Ordinal), "access key");
                    Check.True(keys.SecretKey.StartsWith(Constants.SecretKeyPrefix, StringComparison.Ordinal) && keys.SecretKey.Length > 40, "secret key");

                    ServerSelfResponse self = await RelayFixture.ReadAsync<ServerSelfResponse>(await relay.SignedAsync(keys, HttpMethod.Get, "/v1.0/servers/self", null, ct).ConfigureAwait(false), 200, "self").ConfigureAwait(false);
                    Check.Equal(keys.ServerId, self.Id, "self identifier");
                    Check.Equal("Home", self.Name, "self name");
                    Check.Equal(keys.SecretKey.Substring(keys.SecretKey.Length - 4), self.SecretLastFour, "last four");
                    string selfJson = RelayFixture.Json(self);
                    Check.True(!selfJson.Contains(keys.SecretKey, StringComparison.Ordinal), "self has no secret");

                    RegisteredServer? stored = await relay.Relay.Context.Database.Servers.ReadAsync(keys.ServerId, ct).ConfigureAwait(false);
                    Check.True(stored != null && stored.SecretEncrypted != keys.SecretKey && !String.IsNullOrEmpty(stored.SecretEncrypted), "secret stored encrypted");
                    Check.True(!RelayFixture.Json(stored!).Contains("SecretEncrypted", StringComparison.Ordinal), "encrypted secret not serialized");

                    await RelayFixture.StatusAsync(await relay.SendAsync(HttpMethod.Post, "/v1.0/servers", "{\"Name\":\"\"}", null, null, ct).ConfigureAwait(false), 400, "empty name").ConfigureAwait(false);
                    await RelayFixture.StatusAsync(await relay.SendAsync(HttpMethod.Post, "/v1.0/servers", "not json", null, null, ct).ConfigureAwait(false), 400, "bad JSON").ConfigureAwait(false);
                }
                finally
                {
                    await relay.DisposeAsync().ConfigureAwait(false);
                }
            }
        }

        private static async Task UnsignedAsync(CancellationToken ct)
        {
            {
                RelayFixture relay = await RelayFixture.StartAsync(null, RelayFixture.ExpoToken, ct).ConfigureAwait(false);
                try
                {
                    ServerRegisterResponse keys = await relay.RegisterAsync("Home", ct).ConfigureAwait(false);
                    await RelayFixture.ErrorAsync(await relay.SendAsync(HttpMethod.Get, "/v1.0/servers/self", null, null, null, ct).ConfigureAwait(false), 401, "AuthenticationFailed", "no headers").ConfigureAwait(false);
                    await RelayFixture.ErrorAsync(await relay.SendAsync(HttpMethod.Get, "/v1.0/servers/self", null, Constants.SecretKeyHeader, keys.SecretKey, ct).ConfigureAwait(false), 401, "AuthenticationFailed", "raw secret key").ConfigureAwait(false);

                    HttpRequestMessage mixed = relay.Signed(keys.AccessKey, keys.SecretKey, HttpMethod.Get, "/v1.0/servers/self", null, DateTime.UtcNow, RelayFixture.NewNonce());
                    mixed.Headers.TryAddWithoutValidation(Constants.AdminKeyHeader, RelayFixture.AdminKey);
                    await RelayFixture.ErrorAsync(await relay.Http.SendAsync(mixed, ct).ConfigureAwait(false), 400, "BadRequest", "signature and admin key").ConfigureAwait(false);

                    HttpRequestMessage partial = new HttpRequestMessage(HttpMethod.Get, "/v1.0/servers/self");
                    partial.Headers.TryAddWithoutValidation(Constants.AccessKeyHeader, keys.AccessKey);
                    await RelayFixture.ErrorAsync(await relay.Http.SendAsync(partial, ct).ConfigureAwait(false), 401, "AuthenticationFailed", "access key alone").ConfigureAwait(false);
                    await RelayFixture.ErrorAsync(await relay.SignedAsync("access_unknown", keys.SecretKey, HttpMethod.Get, "/v1.0/servers/self", null, ct).ConfigureAwait(false), 401, "AuthenticationFailed", "unknown access key").ConfigureAwait(false);
                }
                finally
                {
                    await relay.DisposeAsync().ConfigureAwait(false);
                }
            }
        }

        private static async Task TamperingAsync(CancellationToken ct)
        {
            {
                RelayFixture relay = await RelayFixture.StartAsync(null, RelayFixture.ExpoToken, ct).ConfigureAwait(false);
                try
                {
                    ServerRegisterResponse keys = await relay.RegisterAsync("Home", ct).ConfigureAwait(false);
                    await RelayFixture.ErrorAsync(await relay.SignedAsync(keys.AccessKey, keys.SecretKey + "x", HttpMethod.Get, "/v1.0/servers/self", null, ct).ConfigureAwait(false), 401, "AuthenticationFailed", "wrong secret").ConfigureAwait(false);

                    string body = "{\"Platform\":\"Ios\",\"Token\":\"ExponentPushToken[aaaaaaaaaaaaaaaaaaaaaa]\"}";
                    HttpRequestMessage changedBody = relay.Signed(keys.AccessKey, keys.SecretKey, HttpMethod.Post, "/v1.0/devices", body, DateTime.UtcNow, RelayFixture.NewNonce());
                    changedBody.Content = new StringContent(body.Replace("aaaa", "bbbb"), Encoding.UTF8, "application/json");
                    await RelayFixture.ErrorAsync(await relay.Http.SendAsync(changedBody, ct).ConfigureAwait(false), 401, "AuthenticationFailed", "changed body").ConfigureAwait(false);

                    HttpRequestMessage changedPath = relay.Signed(keys.AccessKey, keys.SecretKey, HttpMethod.Get, "/v1.0/devices", null, DateTime.UtcNow, RelayFixture.NewNonce());
                    changedPath.RequestUri = new Uri("/v1.0/servers/self", UriKind.Relative);
                    await RelayFixture.ErrorAsync(await relay.Http.SendAsync(changedPath, ct).ConfigureAwait(false), 401, "AuthenticationFailed", "changed path").ConfigureAwait(false);

                    HttpRequestMessage changedQuery = relay.Signed(keys.AccessKey, keys.SecretKey, HttpMethod.Get, "/v1.0/devices?maxResults=5", null, DateTime.UtcNow, RelayFixture.NewNonce());
                    changedQuery.RequestUri = new Uri("/v1.0/devices?maxResults=6", UriKind.Relative);
                    await RelayFixture.ErrorAsync(await relay.Http.SendAsync(changedQuery, ct).ConfigureAwait(false), 401, "AuthenticationFailed", "changed query").ConfigureAwait(false);

                    HttpRequestMessage changedMethod = relay.Signed(keys.AccessKey, keys.SecretKey, HttpMethod.Get, "/v1.0/servers/self", null, DateTime.UtcNow, RelayFixture.NewNonce());
                    changedMethod.Method = HttpMethod.Delete;
                    await RelayFixture.ErrorAsync(await relay.Http.SendAsync(changedMethod, ct).ConfigureAwait(false), 401, "AuthenticationFailed", "changed method").ConfigureAwait(false);

                    await RelayFixture.StatusAsync(await relay.SignedAsync(keys, HttpMethod.Post, "/v1.0/devices", body, ct).ConfigureAwait(false), 201, "untouched request").ConfigureAwait(false);
                }
                finally
                {
                    await relay.DisposeAsync().ConfigureAwait(false);
                }
            }
        }

        private static async Task CanonicalQueryAsync(CancellationToken ct)
        {
            {
                RelayFixture relay = await RelayFixture.StartAsync(null, RelayFixture.ExpoToken, ct).ConfigureAwait(false);
                try
                {
                    ServerRegisterResponse keys = await relay.RegisterAsync("Home", ct).ConfigureAwait(false);
                    Check.Equal("a=1&a=2&b=x%20y&c=", Wink.Relay.Core.Security.RequestSignature.CanonicalQuery("c&b=x+y&a=2&a=1"), "canonical form");
                    Check.Equal(Wink.Relay.Core.Security.RequestSignature.CanonicalQuery("search=a%2Fb"), Wink.Relay.Core.Security.RequestSignature.CanonicalQuery("search=a/b"), "encoding does not matter");

                    // Signed in one order and sent in another.
                    HttpRequestMessage request = relay.Signed(keys.AccessKey, keys.SecretKey, HttpMethod.Get, "/v1.0/devices?maxResults=5&active=true", null, DateTime.UtcNow, RelayFixture.NewNonce());
                    request.RequestUri = new Uri("/v1.0/devices?active=true&maxResults=5", UriKind.Relative);
                    EnumerationResult<RelayDevice> page = await RelayFixture.ReadAsync<EnumerationResult<RelayDevice>>(await relay.Http.SendAsync(request, ct).ConfigureAwait(false), 200, "reordered query").ConfigureAwait(false);
                    Check.Equal(5, page.MaxResults, "query applied");
                    await RelayFixture.StatusAsync(await relay.SignedAsync(keys, HttpMethod.Get, "/v1.0/devices?search=a%20b&ordering=CreatedAscending", null, ct).ConfigureAwait(false), 200, "encoded query").ConfigureAwait(false);
                }
                finally
                {
                    await relay.DisposeAsync().ConfigureAwait(false);
                }
            }
        }

        private static async Task ReplayAsync(CancellationToken ct)
        {
            {
                RelayFixture relay = await RelayFixture.StartAsync(s => s.Security.ClockSkewSeconds = 60, RelayFixture.ExpoToken, ct).ConfigureAwait(false);
                try
                {
                    ServerRegisterResponse keys = await relay.RegisterAsync("Home", ct).ConfigureAwait(false);
                    string nonce = RelayFixture.NewNonce();
                    DateTime now = DateTime.UtcNow;
                    await RelayFixture.StatusAsync(await relay.Http.SendAsync(relay.Signed(keys.AccessKey, keys.SecretKey, HttpMethod.Get, "/v1.0/servers/self", null, now, nonce), ct).ConfigureAwait(false), 200, "first use").ConfigureAwait(false);
                    ApiErrorResponse replay = await RelayFixture.ErrorAsync(await relay.Http.SendAsync(relay.Signed(keys.AccessKey, keys.SecretKey, HttpMethod.Get, "/v1.0/servers/self", null, now, nonce), ct).ConfigureAwait(false), 401, "AuthenticationFailed", "replay").ConfigureAwait(false);
                    Check.True(replay.Message.Contains("nonce", StringComparison.OrdinalIgnoreCase), "replay message names the nonce");

                    await RelayFixture.ErrorAsync(await relay.Http.SendAsync(relay.Signed(keys.AccessKey, keys.SecretKey, HttpMethod.Get, "/v1.0/servers/self", null, now.AddSeconds(-120), RelayFixture.NewNonce()), ct).ConfigureAwait(false), 401, "AuthenticationFailed", "old date").ConfigureAwait(false);
                    await RelayFixture.ErrorAsync(await relay.Http.SendAsync(relay.Signed(keys.AccessKey, keys.SecretKey, HttpMethod.Get, "/v1.0/servers/self", null, now.AddSeconds(120), RelayFixture.NewNonce()), ct).ConfigureAwait(false), 401, "AuthenticationFailed", "future date").ConfigureAwait(false);
                    await RelayFixture.StatusAsync(await relay.Http.SendAsync(relay.Signed(keys.AccessKey, keys.SecretKey, HttpMethod.Get, "/v1.0/servers/self", null, now.AddSeconds(-30), RelayFixture.NewNonce()), ct).ConfigureAwait(false), 200, "date within skew").ConfigureAwait(false);
                    await RelayFixture.ErrorAsync(await relay.Http.SendAsync(relay.Signed(keys.AccessKey, keys.SecretKey, HttpMethod.Get, "/v1.0/servers/self", null, now, "short"), ct).ConfigureAwait(false), 401, "AuthenticationFailed", "short nonce").ConfigureAwait(false);

                    await relay.Relay.Context.Database.Nonces.PruneAsync(DateTime.UtcNow.AddHours(1), ct).ConfigureAwait(false);
                }
                finally
                {
                    await relay.DisposeAsync().ConfigureAwait(false);
                }
            }
        }

        private static async Task LockoutAsync(CancellationToken ct)
        {
            {
                RelayFixture relay = await RelayFixture.StartAsync(s => s.Security.MaxBadSignaturesPerMinute = 5, RelayFixture.ExpoToken, ct).ConfigureAwait(false);
                try
                {
                    ServerRegisterResponse keys = await relay.RegisterAsync("Home", ct).ConfigureAwait(false);
                    for (int i = 0; i < 4; i++)
                        await RelayFixture.StatusAsync(await relay.SignedAsync(keys.AccessKey, "secret_wrong", HttpMethod.Get, "/v1.0/servers/self", null, ct).ConfigureAwait(false), 401, "wrong signature " + i).ConfigureAwait(false);

                    await RelayFixture.StatusAsync(await relay.SignedAsync(keys, HttpMethod.Get, "/v1.0/servers/self", null, ct).ConfigureAwait(false), 200, "still allowed below the limit").ConfigureAwait(false);
                    await RelayFixture.StatusAsync(await relay.SignedAsync(keys.AccessKey, "secret_wrong", HttpMethod.Get, "/v1.0/servers/self", null, ct).ConfigureAwait(false), 401, "fifth wrong signature").ConfigureAwait(false);

                    using (HttpResponseMessage locked = await relay.SignedAsync(keys, HttpMethod.Get, "/v1.0/servers/self", null, ct).ConfigureAwait(false))
                    {
                        Check.Equal(429, (int)locked.StatusCode, "locked out even with the right secret");
                        Check.True(locked.Headers.RetryAfter?.Delta != null && locked.Headers.RetryAfter.Delta.Value.TotalSeconds > 60, "Retry-After");
                    }

                    ServerRegisterResponse other = await relay.RegisterAsync("Other", ct).ConfigureAwait(false);
                    await RelayFixture.StatusAsync(await relay.SignedAsync(other, HttpMethod.Get, "/v1.0/servers/self", null, ct).ConfigureAwait(false), 200, "other servers unaffected").ConfigureAwait(false);

                    await relay.FlushAuditAsync().ConfigureAwait(false);
                    EnumerationResult<AuditRecord> audit = await relay.Relay.Context.Database.AuditRecords.EnumerateAsync(new AuditRecordQuery { EventType = AuditEventTypeEnum.AuthLockout }, ct).ConfigureAwait(false);
                    Check.Equal(1L, audit.TotalRecords, "lockout audited once");
                    Check.Equal(keys.AccessKey, audit.Objects[0].Principal, "lockout names the access key");
                }
                finally
                {
                    await relay.DisposeAsync().ConfigureAwait(false);
                }
            }
        }

        private static async Task RegistrationLimitAsync(CancellationToken ct)
        {
            {
                RelayFixture relay = await RelayFixture.StartAsync(s => s.Limits.RegistrationsPerIpPerHour = 2, RelayFixture.ExpoToken, ct).ConfigureAwait(false);
                try
                {
                    await relay.RegisterAsync("One", ct).ConfigureAwait(false);
                    await relay.RegisterAsync("Two", ct).ConfigureAwait(false);
                    using (HttpResponseMessage third = await relay.SendAsync(HttpMethod.Post, "/v1.0/servers", "{\"Name\":\"Three\"}", null, null, ct).ConfigureAwait(false))
                    {
                        Check.Equal(429, (int)third.StatusCode, "third registration");
                        Check.True(third.Headers.RetryAfter?.Delta != null, "Retry-After");
                    }

                    await relay.FlushAuditAsync().ConfigureAwait(false);
                    long limited = await relay.Relay.Context.Database.AuditRecords.CountAsync(new AuditRecordQuery { EventType = AuditEventTypeEnum.RegistrationLimited }, ct).ConfigureAwait(false);
                    long registered = await relay.Relay.Context.Database.AuditRecords.CountAsync(new AuditRecordQuery { EventType = AuditEventTypeEnum.ServerRegistered }, ct).ConfigureAwait(false);
                    Check.Equal(1L, limited, "limit audited");
                    Check.Equal(2L, registered, "registrations audited");
                }
                finally
                {
                    await relay.DisposeAsync().ConfigureAwait(false);
                }
            }
        }

        private static async Task AdminKeyAsync(CancellationToken ct)
        {
            {
                RelayFixture relay = await RelayFixture.StartAsync(null, RelayFixture.ExpoToken, ct).ConfigureAwait(false);
                try
                {
                    ServerRegisterResponse keys = await relay.RegisterAsync("Home", ct).ConfigureAwait(false);
                    await RelayFixture.StatusAsync(await relay.AdminAsync(HttpMethod.Get, "/api/v1/servers", null, ct).ConfigureAwait(false), 200, "admin route with admin key").ConfigureAwait(false);
                    await RelayFixture.ErrorAsync(await relay.SendAsync(HttpMethod.Get, "/api/v1/servers", null, Constants.AdminKeyHeader, "wrong", ct).ConfigureAwait(false), 401, "AuthenticationFailed", "wrong admin key").ConfigureAwait(false);
                    await RelayFixture.ErrorAsync(await relay.AdminAsync(HttpMethod.Get, "/v1.0/servers/self", null, ct).ConfigureAwait(false), 403, "AuthorizationFailed", "admin key on a server route").ConfigureAwait(false);
                    await RelayFixture.ErrorAsync(await relay.AdminAsync(HttpMethod.Post, "/v1.0/notifications", "{}", ct).ConfigureAwait(false), 403, "AuthorizationFailed", "admin key cannot send").ConfigureAwait(false);
                    await RelayFixture.ErrorAsync(await relay.SignedAsync(keys, HttpMethod.Get, "/api/v1/servers", null, ct).ConfigureAwait(false), 403, "AuthorizationFailed", "signature on an admin route").ConfigureAwait(false);
                    await RelayFixture.ErrorAsync(await relay.SignedAsync(keys, HttpMethod.Get, "/v1.0/settings", null, ct).ConfigureAwait(false), 403, "AuthorizationFailed", "signature on settings").ConfigureAwait(false);

                    await relay.FlushAuditAsync().ConfigureAwait(false);
                    Check.True(await relay.Relay.Context.Database.AuditRecords.CountAsync(new AuditRecordQuery { EventType = AuditEventTypeEnum.AdminAccess }, ct).ConfigureAwait(false) >= 3, "admin use audited");
                    Check.Equal(1L, await relay.Relay.Context.Database.AuditRecords.CountAsync(new AuditRecordQuery { EventType = AuditEventTypeEnum.AdminDenied }, ct).ConfigureAwait(false), "wrong admin key audited");
                }
                finally
                {
                    await relay.DisposeAsync().ConfigureAwait(false);
                }
            }

            {
                RelayFixture relay = await RelayFixture.StartAsync(s => s.Security.AdminKey = null, RelayFixture.ExpoToken, ct).ConfigureAwait(false);
                try
                {
                    await RelayFixture.ErrorAsync(await relay.SendAsync(HttpMethod.Get, "/api/v1/servers", null, Constants.AdminKeyHeader, "anything", ct).ConfigureAwait(false), 401, "AuthenticationFailed", "admin routes off without a key").ConfigureAwait(false);
                }
                finally
                {
                    await relay.DisposeAsync().ConfigureAwait(false);
                }
            }
        }

        private static async Task DisabledAsync(CancellationToken ct)
        {
            {
                RelayFixture relay = await RelayFixture.StartAsync(null, RelayFixture.ExpoToken, ct).ConfigureAwait(false);
                try
                {
                    ServerRegisterResponse keys = await relay.RegisterAsync("Home", ct).ConfigureAwait(false);
                    ServerDetails details = await RelayFixture.ReadAsync<ServerDetails>(await relay.AdminAsync(HttpMethod.Put, "/api/v1/servers/" + keys.ServerId, "{\"Active\":false,\"DisabledReason\":\"Abuse\"}", ct).ConfigureAwait(false), 200, "disable").ConfigureAwait(false);
                    Check.True(!details.Server.Active, "disabled");
                    ApiErrorResponse refused = await RelayFixture.ErrorAsync(await relay.SignedAsync(keys, HttpMethod.Get, "/v1.0/servers/self", null, ct).ConfigureAwait(false), 401, "ServerDisabled", "disabled server").ConfigureAwait(false);
                    Check.True(refused.Message.Contains("Abuse", StringComparison.Ordinal), "reason in the message");

                    await RelayFixture.StatusAsync(await relay.AdminAsync(HttpMethod.Put, "/api/v1/servers/" + keys.ServerId, "{\"Active\":true}", ct).ConfigureAwait(false), 200, "enable").ConfigureAwait(false);
                    await RelayFixture.StatusAsync(await relay.SignedAsync(keys, HttpMethod.Get, "/v1.0/servers/self", null, ct).ConfigureAwait(false), 200, "enabled again").ConfigureAwait(false);
                    RegisteredServer? stored = await relay.Relay.Context.Database.Servers.ReadAsync(keys.ServerId, ct).ConfigureAwait(false);
                    Check.True(stored!.DisabledReason == null, "reason cleared");
                }
                finally
                {
                    await relay.DisposeAsync().ConfigureAwait(false);
                }
            }
        }

        private static async Task RotationAsync(CancellationToken ct)
        {
            {
                RelayFixture relay = await RelayFixture.StartAsync(null, RelayFixture.ExpoToken, ct).ConfigureAwait(false);
                try
                {
                    ServerRegisterResponse keys = await relay.RegisterAsync("Home", ct).ConfigureAwait(false);
                    ServerRotateResponse rotated = await RelayFixture.ReadAsync<ServerRotateResponse>(await relay.SignedAsync(keys, HttpMethod.Post, "/v1.0/servers/self/rotate", null, ct).ConfigureAwait(false), 200, "rotate").ConfigureAwait(false);
                    Check.Equal(keys.AccessKey, rotated.AccessKey, "access key kept");
                    Check.True(rotated.SecretKey != keys.SecretKey, "new secret");
                    Check.True(rotated.PreviousSecretExpiresUtc > DateTime.UtcNow.AddMinutes(4), "grace time");
                    await RelayFixture.StatusAsync(await relay.SignedAsync(keys.AccessKey, rotated.SecretKey, HttpMethod.Get, "/v1.0/servers/self", null, ct).ConfigureAwait(false), 200, "new secret works").ConfigureAwait(false);
                    await RelayFixture.StatusAsync(await relay.SignedAsync(keys, HttpMethod.Get, "/v1.0/servers/self", null, ct).ConfigureAwait(false), 200, "old secret works during grace").ConfigureAwait(false);

                    ServerRotateResponse again = await RelayFixture.ReadAsync<ServerRotateResponse>(await relay.SignedAsync(keys.AccessKey, rotated.SecretKey, HttpMethod.Post, "/v1.0/servers/self/rotate", null, ct).ConfigureAwait(false), 200, "rotate again").ConfigureAwait(false);
                    await RelayFixture.StatusAsync(await relay.SignedAsync(keys, HttpMethod.Get, "/v1.0/servers/self", null, ct).ConfigureAwait(false), 401, "secret from two rotations ago").ConfigureAwait(false);
                    await RelayFixture.StatusAsync(await relay.SignedAsync(keys.AccessKey, again.SecretKey, HttpMethod.Get, "/v1.0/servers/self", null, ct).ConfigureAwait(false), 200, "latest secret").ConfigureAwait(false);
                }
                finally
                {
                    await relay.DisposeAsync().ConfigureAwait(false);
                }
            }

            {
                RelayFixture relay = await RelayFixture.StartAsync(s => s.Security.RotationGraceSeconds = 0, RelayFixture.ExpoToken, ct).ConfigureAwait(false);
                try
                {
                    ServerRegisterResponse keys = await relay.RegisterAsync("Home", ct).ConfigureAwait(false);
                    await RelayFixture.StatusAsync(await relay.SignedAsync(keys, HttpMethod.Post, "/v1.0/servers/self/rotate", null, ct).ConfigureAwait(false), 200, "rotate").ConfigureAwait(false);
                    await RelayFixture.StatusAsync(await relay.SignedAsync(keys, HttpMethod.Get, "/v1.0/servers/self", null, ct).ConfigureAwait(false), 401, "old secret without grace").ConfigureAwait(false);
                }
                finally
                {
                    await relay.DisposeAsync().ConfigureAwait(false);
                }
            }
        }

        private static async Task DeleteSelfAsync(CancellationToken ct)
        {
            {
                RelayFixture relay = await RelayFixture.StartAsync(null, RelayFixture.ExpoToken, ct).ConfigureAwait(false);
                try
                {
                    ServerRegisterResponse keys = await relay.RegisterAsync("Home", ct).ConfigureAwait(false);
                    await RelayFixture.StatusAsync(await relay.SignedAsync(keys, HttpMethod.Post, "/v1.0/devices", "{\"Platform\":\"Android\",\"Token\":\"ExponentPushToken[delete-me]\"}", ct).ConfigureAwait(false), 201, "device").ConfigureAwait(false);
                    await RelayFixture.StatusAsync(await relay.SignedAsync(keys, HttpMethod.Delete, "/v1.0/servers/self", null, ct).ConfigureAwait(false), 204, "leave").ConfigureAwait(false);
                    await RelayFixture.StatusAsync(await relay.SignedAsync(keys, HttpMethod.Get, "/v1.0/servers/self", null, ct).ConfigureAwait(false), 401, "keys stop working").ConfigureAwait(false);
                    Check.Equal(0L, await relay.Relay.Context.Database.Devices.CountAsync(new DeviceQuery(), ct).ConfigureAwait(false), "devices deleted with the server");
                }
                finally
                {
                    await relay.DisposeAsync().ConfigureAwait(false);
                }
            }
        }
    }
}

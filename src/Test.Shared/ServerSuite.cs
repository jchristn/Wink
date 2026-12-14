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
    using Wink.Core.Requests;
    using Wink.Core.Responses;
    using Wink.Server.Classes;

    /// <summary>
    /// System, sign-in, settings, and request history routes over HTTP.
    /// </summary>
    public static class ServerSuite
    {
        private const string _Id = "Server";

        /// <summary>
        /// Build the suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Create()
        {
            return new TestSuiteDescriptor(_Id, "REST server", new TestCaseDescriptor[]
            {
                new TestCaseDescriptor(_Id, "Anonymous", "Health and documentation need no sign-in, and everything else does", AnonymousAsync),
                new TestCaseDescriptor(_Id, "SignIn", "Sign in, look up the caller, refresh, and sign out", SignInAsync),
                new TestCaseDescriptor(_Id, "RateLimit", "Repeated wrong passwords are refused for a minute, and are audited", RateLimitAsync),
                new TestCaseDescriptor(_Id, "SettingsRoutes", "Secrets in settings are masked", SettingsRoutesAsync),
                new TestCaseDescriptor(_Id, "History", "Requests are captured without secrets, and lists accept both GET and POST", HistoryAsync),
                new TestCaseDescriptor(_Id, "Cors", "Browsers on another origin may call the API", CorsAsync)
            });
        }

        private static async Task AnonymousAsync(CancellationToken ct)
        {
            ServerFixture f = await ServerFixture.SharedAsync(ct).ConfigureAwait(false);

            HealthResponse health = await f.JsonAsync<HealthResponse>(HttpMethod.Get, "/v1.0/api/health", null, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.Equal(ServerVersion.Value, health.Version, "version");
            string openApi = await f.ExpectAsync(HttpMethod.Get, "/openapi.json", null, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
            JsonElement camera = JsonDocument.Parse(openApi).RootElement.GetProperty("paths").GetProperty("/api/v1/cameras").GetProperty("post").GetProperty("requestBody")
                .GetProperty("content").GetProperty("application/json").GetProperty("schema").GetProperty("properties");
            Check.True(camera.TryGetProperty("Password", out _), "the camera body documents Password");
            Check.True(!camera.TryGetProperty("LastSeenUtc", out _), "the camera body leaves out fields the server sets");

            HashSet<string> open = new HashSet<string> { "/", "/v1.0/api/health" };
            int closed = 0;
            foreach (string route in f.Server.Routes)
            {
                string[] parts = route.Split(' ', 2);
                string path = parts[1];
                Check.True(openApi.Contains("\"" + path + "\""), path + " is documented");
                if (open.Contains(path) || (parts[0] == "POST" && path == "/v1.0/token")) continue;
                string url = path.Replace("{id}", "x").Replace("{ticket}", "x").Replace("{file}", "x").Replace("{key}", "x");

                // Public links to clips need no sign-in: an unknown link is not found.
                bool shared = path.StartsWith("/api/v1/shared/", StringComparison.Ordinal);
                await f.ExpectAsync(new HttpMethod(parts[0]), url, null, null, shared ? HttpStatusCode.NotFound : HttpStatusCode.Unauthorized, ct).ConfigureAwait(false);
                if (shared) continue;
                closed++;
            }

            Check.True(closed > 50, "checked " + closed + " closed routes");
        }

        private static async Task SignInAsync(CancellationToken ct)
        {
            ServerFixture f = await ServerFixture.SharedAsync(ct).ConfigureAwait(false);
            string admin = await f.AdminAsync(ct).ConfigureAwait(false);

            PrincipalDetails me = await f.JsonAsync<PrincipalDetails>(HttpMethod.Get, "/v1.0/token/details", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.True(me.PrincipalName == ServerFixture.AdminEmail && !me.PasswordIsDefault, "caller");
            TokenResponse next = await f.JsonAsync<TokenResponse>(HttpMethod.Post, "/v1.0/token/refresh", admin, null, HttpStatusCode.Created, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Get, "/v1.0/token", admin, null, HttpStatusCode.Unauthorized, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Get, "/v1.0/token", next.Token, null, HttpStatusCode.NoContent, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Delete, "/v1.0/token", next.Token, null, HttpStatusCode.NoContent, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Get, "/v1.0/token", next.Token, null, HttpStatusCode.Unauthorized, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Post, "/v1.0/token", null, "{", HttpStatusCode.BadRequest, ct).ConfigureAwait(false);

            using (HttpRequestMessage mixed = new HttpRequestMessage(HttpMethod.Get, "/v1.0/token"))
            {
                mixed.Headers.Add("x-token", "b");
                mixed.Headers.Add("x-access-key", "a");
                using (HttpResponseMessage response = await f.Http.SendAsync(mixed, ct).ConfigureAwait(false)) Check.Equal(HttpStatusCode.Unauthorized, response.StatusCode, "two sign-in methods at once");
            }
        }

        private static async Task RateLimitAsync(CancellationToken ct)
        {
            using (ServerFixture f = await ServerFixture.StartAsync(s => s.Security.MaxFailedSignInsPerMinute = 3, null, ct).ConfigureAwait(false))
            {
                string token = await f.AdminAsync(ct).ConfigureAwait(false);
                TokenRequest wrong = new TokenRequest { Email = ServerFixture.AdminEmail, Password = "nope" };
                for (int i = 0; i < 3; i++) await f.ExpectAsync(HttpMethod.Post, "/v1.0/token", null, wrong, HttpStatusCode.Unauthorized, ct).ConfigureAwait(false);
                await f.ExpectAsync(HttpMethod.Post, "/v1.0/token", null, wrong, HttpStatusCode.TooManyRequests, ct).ConfigureAwait(false);
                wrong.Password = ServerFixture.AdminPassword;
                await f.ExpectAsync(HttpMethod.Post, "/v1.0/token", null, wrong, HttpStatusCode.TooManyRequests, ct).ConfigureAwait(false);
                EnumerationResult<AuditRecord> audit = new EnumerationResult<AuditRecord>();
                for (int i = 0; i < 50 && audit.TotalRecords < 3; i++)
                {
                    await Task.Delay(50, ct).ConfigureAwait(false);
                    audit = await f.JsonAsync<EnumerationResult<AuditRecord>>(HttpMethod.Get, "/api/v1/audit?eventType=LoginFailure", token, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                }

                Check.Equal(3L, audit.TotalRecords, "audit records");
            }
        }

        private static async Task SettingsRoutesAsync(CancellationToken ct)
        {
            ServerFixture f = await ServerFixture.SharedAsync(ct).ConfigureAwait(false);
            string admin = await f.AdminAsync(ct).ConfigureAwait(false);

            string text = await f.ExpectAsync(HttpMethod.Get, "/v1.0/settings", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.True(!text.Contains(f.Settings.Settings.Security.EncryptionKey!), "masked");
        }

        private static async Task HistoryAsync(CancellationToken ct)
        {
            ServerFixture f = await ServerFixture.SharedAsync(ct).ConfigureAwait(false);
            string admin = await f.AdminAsync(ct).ConfigureAwait(false);

            string marker = "marker" + Guid.NewGuid().ToString("N");
            await f.ExpectAsync(HttpMethod.Get, "/api/v1/cameras?search=" + marker, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.True(await f.Server.FlushRequestHistoryAsync(5000, ct).ConfigureAwait(false), "flushed");
            EnumerationResult<RequestHistoryEntry> page = await f.JsonAsync<EnumerationResult<RequestHistoryEntry>>(HttpMethod.Post, "/v1.0/api/request-history/enumerate", admin, new RequestHistoryQuery { MaxResults = 1000 }, HttpStatusCode.OK, ct).ConfigureAwait(false);
            RequestHistoryEntry entry = page.Objects.First(e => e.Path.Contains("cameras") && (e.Url ?? String.Empty).Contains(marker));
            string full = await f.ExpectAsync(HttpMethod.Get, "/v1.0/api/request-history/" + entry.Id, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
            Check.True(!full.Contains(admin), "the token is not stored");
            foreach (RequestHistoryEntry signIn in page.Objects.Where(e => e.Path == "/v1.0/token"))
            {
                string stored = await f.ExpectAsync(HttpMethod.Get, "/v1.0/api/request-history/" + signIn.Id, admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
                Check.True(!stored.Contains(ServerFixture.AdminPassword), "the password is not stored");
            }

            await f.ExpectAsync(HttpMethod.Get, "/v1.0/api/request-history?ordering=sideways", admin, null, HttpStatusCode.BadRequest, ct).ConfigureAwait(false);
            await f.ExpectAsync(HttpMethod.Get, "/v1.0/api/request-history/summary", admin, null, HttpStatusCode.OK, ct).ConfigureAwait(false);
        }

        private static async Task CorsAsync(CancellationToken ct)
        {
            ServerFixture f = await ServerFixture.SharedAsync(ct).ConfigureAwait(false);

            using (HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Options, "/api/v1/cameras"))
            {
                request.Headers.Add("Origin", "http://127.0.0.1:8801");
                request.Headers.Add("Access-Control-Request-Method", "PUT");
                using (HttpResponseMessage response = await f.Http.SendAsync(request, ct).ConfigureAwait(false))
                {
                    Check.Equal(HttpStatusCode.NoContent, response.StatusCode, "preflight");
                    Check.Equal("*", response.Headers.GetValues("Access-Control-Allow-Origin").Single(), "origin");
                }
            }
        }
    }
}

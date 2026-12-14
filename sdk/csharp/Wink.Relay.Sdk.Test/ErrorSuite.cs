namespace Wink.Relay.Sdk.Test
{
    using System;
    using System.Collections.Generic;
    using System.Net.Http;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using global::Test.Shared;
    using Touchstone.Core;

    /// <summary>
    /// How relay errors reach callers.
    /// </summary>
    public static class ErrorSuite
    {
        private const string _Id = "SdkErrors";

        /// <summary>
        /// Build the suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Create()
        {
            return new TestSuiteDescriptor(_Id, "SDK errors", new TestCaseDescriptor[]
            {
                new TestCaseDescriptor(_Id, "Unauthorized", "Wrong keys and a disabled server map to 401 with a reason", UnauthorizedAsync),
                new TestCaseDescriptor(_Id, "NotFoundAndConflict", "A missing device maps to 404 and a full server to 409", NotFoundAndConflictAsync),
                new TestCaseDescriptor(_Id, "TooManyRequests", "Limits map to 429 with Retry-After", TooManyRequestsAsync),
                new TestCaseDescriptor(_Id, "BadRequest", "Validation errors map to 400 with details", BadRequestAsync),
                new TestCaseDescriptor(_Id, "Unreachable", "An unreachable relay maps to status 0", UnreachableAsync)
            });
        }

        private static async Task UnauthorizedAsync(CancellationToken ct)
        {
            {
                RelayHost host = await RelayHost.StartAsync(null, ct).ConfigureAwait(false);
                try
                {
                    using (RelayClient client = new RelayClient(host.BaseUrl))
                    {
                        RegisterServerResponse keys = await client.RegisterAsync("Home", null, ct).ConfigureAwait(false);
                        using (RelayClient wrong = new RelayClient(host.BaseUrl, keys.AccessKey, keys.SecretKey + "x"))
                        {
                            RelayException ex = await Check.FailsAsync(() => wrong.GetSelfAsync(ct), 401, "AuthenticationFailed", "wrong secret").ConfigureAwait(false);
                            Check.True(ex.RequestId != null, "request identifier");
                        }

                        using (HttpClient http = new HttpClient())
                        using (HttpRequestMessage disable = new HttpRequestMessage(HttpMethod.Put, host.BaseUrl + "/api/v1/servers/" + keys.ServerId))
                        {
                            disable.Headers.Add("x-api-key", RelayHost.AdminKey);
                            disable.Content = new StringContent("{\"Active\":false,\"DisabledReason\":\"Testing\"}", Encoding.UTF8, "application/json");
                            using (HttpResponseMessage response = await http.SendAsync(disable, ct).ConfigureAwait(false))
                            {
                                Check.Equal(200, (int)response.StatusCode, "disable");
                            }
                        }

                        RelayException disabled = await Check.FailsAsync(() => client.GetSelfAsync(ct), 401, "ServerDisabled", "disabled server").ConfigureAwait(false);
                        Check.True(disabled.Message.Contains("Testing", StringComparison.Ordinal), "reason in the message");
                    }
                }
                finally
                {
                    await host.DisposeAsync().ConfigureAwait(false);
                }
            }
        }

        private static async Task NotFoundAndConflictAsync(CancellationToken ct)
        {
            {
                RelayHost host = await RelayHost.StartAsync(s => s.Limits.DevicesPerServer = 1, ct).ConfigureAwait(false);
                try
                {
                    using (RelayClient client = new RelayClient(host.BaseUrl))
                    {
                        await client.RegisterAsync("Home", null, ct).ConfigureAwait(false);
                        await Check.FailsAsync(() => client.DeleteDeviceAsync("rdv_missing", ct), 404, "NotFound", "missing device").ConfigureAwait(false);
                        await client.RegisterDeviceAsync(PlatformEnum.Ios, "ExponentPushToken[one]", ct).ConfigureAwait(false);
                        await Check.FailsAsync(() => client.RegisterDeviceAsync(PlatformEnum.Ios, "ExponentPushToken[two]", ct), 409, "Conflict", "full server").ConfigureAwait(false);
                    }
                }
                finally
                {
                    await host.DisposeAsync().ConfigureAwait(false);
                }
            }
        }

        private static async Task TooManyRequestsAsync(CancellationToken ct)
        {
            {
                RelayHost host = await RelayHost.StartAsync(s => { s.Limits.RegistrationsPerIpPerHour = 1; s.Limits.PushesPerServerPerHour = 1; }, ct).ConfigureAwait(false);
                try
                {
                    using (RelayClient client = new RelayClient(host.BaseUrl))
                    {
                        await client.RegisterAsync("Home", null, ct).ConfigureAwait(false);
                        using (RelayClient second = new RelayClient(host.BaseUrl))
                        {
                            RelayException ex = await Check.FailsAsync(() => second.RegisterAsync("Other", null, ct), 429, "TooManyRequests", "registration limit").ConfigureAwait(false);
                            Check.True(ex.RetryAfterSeconds != null && ex.RetryAfterSeconds > 0, "Retry-After");
                        }

                        RelayDevice device = (await client.RegisterDeviceAsync(PlatformEnum.Ios, "ExponentPushToken[ok]", ct).ConfigureAwait(false)).Device;
                        NotificationRequest request = new NotificationRequest { DeviceIds = new List<string> { device.Id }, Title = "Motion" };
                        await client.SendAsync(request, ct).ConfigureAwait(false);
                        RelayException limited = await Check.FailsAsync(() => client.SendAsync(request, ct), 429, "TooManyRequests", "server push limit").ConfigureAwait(false);
                        Check.True(limited.RetryAfterSeconds != null, "Retry-After on the push limit");
                    }
                }
                finally
                {
                    await host.DisposeAsync().ConfigureAwait(false);
                }
            }
        }

        private static async Task BadRequestAsync(CancellationToken ct)
        {
            {
                RelayHost host = await RelayHost.StartAsync(null, ct).ConfigureAwait(false);
                try
                {
                    using (RelayClient client = new RelayClient(host.BaseUrl))
                    {
                        await Check.FailsAsync(() => client.RegisterAsync("", null, ct), 400, "BadRequest", "empty name").ConfigureAwait(false);
                        await client.RegisterAsync("Home", null, ct).ConfigureAwait(false);
                        RelayException ex = await Check.FailsAsync(() => client.RegisterDeviceAsync(PlatformEnum.Ios, "not-a-token", ct), 400, "BadRequest", "bad token").ConfigureAwait(false);
                        Check.True(ex.Details.Count > 0, "details");
                        await Check.FailsAsync(() => client.SendAsync(new NotificationRequest(), ct), 400, "BadRequest", "empty alert").ConfigureAwait(false);
                    }
                }
                finally
                {
                    await host.DisposeAsync().ConfigureAwait(false);
                }
            }
        }

        private static async Task UnreachableAsync(CancellationToken ct)
        {
            using (RelayClient client = new RelayClient("http://127.0.0.1:" + FakeExpoPush.FreePort()))
            {
                RelayException ex = await Check.FailsAsync(() => client.RegisterAsync("Home", null, ct), 0, null, "unreachable").ConfigureAwait(false);
                Check.True(ex.Reason == null, "no reason");
            }

            bool refused = false;
            try
            {
                using (RelayClient bad = new RelayClient("ftp://127.0.0.1"))
                {
                }
            }
            catch (ArgumentException)
            {
                refused = true;
            }

            Check.True(refused, "only http and https URLs");
        }
    }
}

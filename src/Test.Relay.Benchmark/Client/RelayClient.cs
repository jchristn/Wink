namespace Test.Relay.Benchmark.Client
{
    using System;
    using System.Diagnostics;
    using System.Net.Http;
    using System.Net.Http.Headers;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Typed client for the relay's public routes. It is the only place in the harness that knows the relay's routes and
    /// payload shapes. Thread safety: safe for concurrent use.
    /// </summary>
    public class RelayClient
    {
        #region Public-Members

        /// <summary>
        /// Path of the health route.
        /// </summary>
        public const string HealthPath = "/v1.0/api/health";

        /// <summary>
        /// Path of the server registration route.
        /// </summary>
        public const string ServersPath = "/v1.0/servers";

        /// <summary>
        /// Path of the device routes.
        /// </summary>
        public const string DevicesPath = "/v1.0/devices";

        /// <summary>
        /// Path of the notification route.
        /// </summary>
        public const string NotificationsPath = "/v1.0/notifications";

        /// <summary>
        /// Base URL.
        /// </summary>
        public string BaseUrl { get; }

        #endregion

        #region Private-Members

        private readonly HttpClient _Http;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="http">Pooled client.</param>
        /// <param name="baseUrl">Relay base URL.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
        public RelayClient(HttpClient http, string baseUrl)
        {
            _Http = http ?? throw new ArgumentNullException(nameof(http));
            BaseUrl = (baseUrl ?? throw new ArgumentNullException(nameof(baseUrl))).TrimEnd('/');
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// GET /v1.0/api/health.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Call.</returns>
        public Task<RelayCall<HealthBody>> HealthAsync(CancellationToken token)
        {
            return SendAsync<HealthBody>(HttpMethod.Get, HealthPath, String.Empty, null, null, TamperEnum.None, token);
        }

        /// <summary>
        /// POST /v1.0/servers, anonymous.
        /// </summary>
        /// <param name="name">Server name.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Call.</returns>
        public Task<RelayCall<RegisteredServerBody>> RegisterServerAsync(string name, CancellationToken token)
        {
            RegisterServerBody body = new RegisterServerBody { Name = name, Version = "benchmark" };
            return SendAsync<RegisteredServerBody>(HttpMethod.Post, ServersPath, String.Empty, Serialize(body), null, TamperEnum.None, token);
        }

        /// <summary>
        /// POST /v1.0/devices, signed.
        /// </summary>
        /// <param name="server">Server keys.</param>
        /// <param name="platform">Ios or Android.</param>
        /// <param name="pushToken">Expo push token.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Call.</returns>
        public Task<RelayCall<DeviceBody>> RegisterDeviceAsync(ServerCredentials server, string platform, string pushToken, CancellationToken token)
        {
            RegisterDeviceBody body = new RegisterDeviceBody { Platform = platform, Token = pushToken };
            return SendAsync<DeviceBody>(HttpMethod.Post, DevicesPath, String.Empty, Serialize(body), server, TamperEnum.None, token);
        }

        /// <summary>
        /// GET /v1.0/devices, signed, one page of up to 1000.
        /// </summary>
        /// <param name="server">Server keys.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Call.</returns>
        public Task<RelayCall<DeviceListBody>> ListDevicesAsync(ServerCredentials server, CancellationToken token)
        {
            return SendAsync<DeviceListBody>(HttpMethod.Get, DevicesPath, "maxResults=1000", null, server, TamperEnum.None, token);
        }

        /// <summary>
        /// POST /v1.0/notifications, signed, optionally spoiled.
        /// </summary>
        /// <param name="server">Server keys.</param>
        /// <param name="notification">Alert.</param>
        /// <param name="tamper">How to spoil the request.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Call.</returns>
        public Task<RelayCall<NotificationResponseBody>> SendNotificationAsync(ServerCredentials server, NotificationBody notification, TamperEnum tamper, CancellationToken token)
        {
            return SendAsync<NotificationResponseBody>(HttpMethod.Post, NotificationsPath, String.Empty, Serialize(notification), server, tamper, token);
        }

        #endregion

        #region Private-Methods

        private static byte[] Serialize(object value)
        {
            return JsonSerializer.SerializeToUtf8Bytes(value, value.GetType(), BenchmarkJson.Compact);
        }

        private async Task<RelayCall<T>> SendAsync<T>(HttpMethod method, string path, string query, byte[]? body, ServerCredentials? server, TamperEnum tamper, CancellationToken token) where T : class
        {
            byte[] bytes = body ?? Array.Empty<byte>();
            string date = RequestSigner.FormatDate(tamper == TamperEnum.StaleDate ? DateTime.UtcNow.AddMinutes(-10) : DateTime.UtcNow);
            string nonce = RequestSigner.NewNonce();

            if (tamper == TamperEnum.ReusedNonce)
            {
                RelayCall<T> first = await SendOnceAsync<T>(method, path, query, bytes, server, TamperEnum.None, date, nonce, token).ConfigureAwait(false);
                RelayCall<T> second = await SendOnceAsync<T>(method, path, query, bytes, server, TamperEnum.None, date, nonce, token).ConfigureAwait(false);
                second.PriorStatusCode = first.StatusCode;
                return second;
            }

            return await SendOnceAsync<T>(method, path, query, bytes, server, tamper, date, nonce, token).ConfigureAwait(false);
        }

        private async Task<RelayCall<T>> SendOnceAsync<T>(HttpMethod method, string path, string query, byte[] body, ServerCredentials? server, TamperEnum tamper, string date, string nonce, CancellationToken token) where T : class
        {
            RelayCall<T> call = new RelayCall<T>();
            string url = BaseUrl + path + (query.Length > 0 ? "?" + query : String.Empty);
            using (HttpRequestMessage request = new HttpRequestMessage(method, url))
            {
                byte[] sent = body;
                if (tamper == TamperEnum.ChangedBody && body.Length > 0)
                {
                    // Sign the real body, then send one with a different title: what an attacker who changes a request in
                    // flight would send.
                    sent = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(body).Replace("\"Title\":\"", "\"Title\":\"Changed ", StringComparison.Ordinal));
                }

                if (method != HttpMethod.Get)
                {
                    request.Content = new ByteArrayContent(sent);
                    request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json") { CharSet = "utf-8" };
                }

                if (server != null && tamper != TamperEnum.NoAuth) AddSignature(request, method, path, query, body, server, tamper, date, nonce);

                Stopwatch watch = Stopwatch.StartNew();
                try
                {
                    using (HttpResponseMessage response = await _Http.SendAsync(request, HttpCompletionOption.ResponseContentRead, token).ConfigureAwait(false))
                    {
                        call.StatusCode = (int)response.StatusCode;
                        call.Body = await response.Content.ReadAsStringAsync(token).ConfigureAwait(false);
                    }
                }
                catch (HttpRequestException ex)
                {
                    call.Error = "transport: " + ex.Message;
                }
                catch (TaskCanceledException ex) when (!token.IsCancellationRequested)
                {
                    call.Error = "timeout: " + ex.Message;
                }

                watch.Stop();
                call.ElapsedMs = watch.Elapsed.TotalMilliseconds;
            }

            string trimmed = call.Body.TrimStart();
            call.BodyIsJson = trimmed.StartsWith('{') || trimmed.StartsWith('[');
            if (call.StatusCode >= 200 && call.StatusCode < 300 && call.BodyIsJson)
            {
                try
                {
                    call.Value = JsonSerializer.Deserialize<T>(call.Body, BenchmarkJson.Compact);
                }
                catch (JsonException ex)
                {
                    call.Error = "parse: " + ex.Message;
                }
            }

            return call;
        }

        private static void AddSignature(HttpRequestMessage request, HttpMethod method, string path, string query, byte[] body, ServerCredentials server, TamperEnum tamper, string date, string nonce)
        {
            string accessKey = tamper == TamperEnum.UnknownAccessKey ? "access_" + new string('0', 32) : server.AccessKey;
            string secret = tamper == TamperEnum.WrongSecret ? "not-the-secret-key-of-this-server" : server.SecretKey;
            string signature = tamper == TamperEnum.BadSignature
                ? RequestSigner.Base64Url(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32))
                : RequestSigner.Sign(secret, RequestSigner.Canonicalize(method.Method, path, query, date, nonce, body));

            request.Headers.TryAddWithoutValidation("x-access-key", accessKey);
            request.Headers.TryAddWithoutValidation("x-date", date);
            request.Headers.TryAddWithoutValidation("x-nonce", nonce);
            request.Headers.TryAddWithoutValidation("x-signature", signature);
            if (tamper == TamperEnum.TwoSchemes) request.Headers.TryAddWithoutValidation("x-api-key", "wink-relay-benchmark-admin-key-not-for-production");
        }

        #endregion
    }
}

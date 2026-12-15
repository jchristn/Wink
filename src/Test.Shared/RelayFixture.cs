namespace Test.Shared
{
    using System;
    using System.IO;
    using System.Net.Http;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Wink.Relay.Core;
    using Wink.Relay.Core.Responses;
    using Wink.Relay.Core.Security;
    using Wink.Relay.Core.Serialization;
    using Wink.Relay.Core.Settings;
    using Wink.Relay.Server;

    /// <summary>
    /// A relay on a free port of 127.0.0.1 with its own database, log, and fake Expo. Dispose it to stop everything.
    /// </summary>
    public sealed class RelayFixture : IAsyncDisposable
    {
        #region Public-Members

        /// <summary>
        /// Admin key of the relay.
        /// </summary>
        public const string AdminKey = "test-admin-key-0123456789";

        /// <summary>
        /// Expo access token the relay sends and the fake accepts.
        /// </summary>
        public const string ExpoToken = "test-expo-token-0123456789";

        /// <summary>
        /// The relay.
        /// </summary>
        public RelayServer Relay { get; }

        /// <summary>
        /// Settings.
        /// </summary>
        public RelaySettingsManager Settings { get; }

        /// <summary>
        /// The fake Expo.
        /// </summary>
        public FakeExpoPush Expo { get; }

        /// <summary>
        /// Directory with the database, settings file, and log.
        /// </summary>
        public string Directory { get; }

        /// <summary>
        /// Log file.
        /// </summary>
        public string LogFile { get; }

        /// <summary>
        /// HTTP client for the relay.
        /// </summary>
        public HttpClient Http { get; }

        /// <summary>
        /// Relay URL.
        /// </summary>
        public string BaseUrl
        {
            get
            {
                return Relay.BaseUrl;
            }
        }

        #endregion

        #region Private-Members

        private readonly LoggingModule _Logging;

        #endregion

        #region Constructors-and-Factories

        private RelayFixture(RelayServer relay, RelaySettingsManager settings, FakeExpoPush expo, string directory, string logFile, LoggingModule logging)
        {
            Relay = relay;
            Settings = settings;
            Expo = expo;
            Directory = directory;
            LogFile = logFile;
            _Logging = logging;
            Http = new HttpClient { BaseAddress = new Uri(relay.BaseUrl), Timeout = TimeSpan.FromSeconds(30) };
        }

        /// <summary>
        /// Start a relay.
        /// </summary>
        /// <param name="configure">Changes to the settings before start, or null.</param>
        /// <param name="expoToken">Bearer token that the fake Expo accepts; the relay always sends <see cref="ExpoToken"/>.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Fixture.</returns>
        public static async Task<RelayFixture> StartAsync(Action<RelaySettings>? configure = null, string expoToken = ExpoToken, CancellationToken token = default)
        {
            string directory = Path.Combine(TestEnvironment.Root, "relay-" + Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(directory);
            FakeExpoPush expo = new FakeExpoPush(expoToken);

            RelaySettings settings = new RelaySettings();
            settings.Rest.Hostname = "127.0.0.1";
            settings.Rest.Port = FakeExpoPush.FreePort();
            settings.Database.Filename = Path.Combine(directory, "relay.db");
            settings.Security.AdminKey = AdminKey;
            settings.Expo.AccessToken = ExpoToken;
            settings.Expo.BaseUrl = expo.BaseUrl;
            settings.Expo.TimeoutMs = 5000;
            settings.Expo.ReceiptDelaySeconds = 0;
            settings.Expo.ReceiptIntervalSeconds = 3600;
            settings.Logging.ConsoleLogging = false;
            settings.Logging.LogDirectory = null;
            settings.Telemetry.Enable = false;
            configure?.Invoke(settings);

            RelaySettingsManager manager = new RelaySettingsManager(settings, Path.Combine(directory, "relay.json"));
            string logFile = Path.Combine(directory, "relay.log");
            LoggingModule logging = new LoggingModule(logFile, FileLoggingMode.SingleLogFile, false);
            logging.Settings.MinimumSeverity = Severity.Debug;
            RelayServer relay = new RelayServer(manager, logging);
            await relay.StartAsync(token).ConfigureAwait(false);
            return new RelayFixture(relay, manager, expo, directory, logFile, logging);
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Register a server.
        /// </summary>
        /// <param name="name">Name.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Keys.</returns>
        public async Task<ServerRegisterResponse> RegisterAsync(string name = "Test home", CancellationToken token = default)
        {
            using (HttpResponseMessage response = await SendAsync(HttpMethod.Post, "/v1.0/servers", "{\"Name\":\"" + name + "\",\"Version\":\"0.2.0\"}", null, null, token).ConfigureAwait(false))
            {
                Check.Equal(201, (int)response.StatusCode, "registration status");
                return Read<ServerRegisterResponse>(await response.Content.ReadAsStringAsync(token).ConfigureAwait(false));
            }
        }

        /// <summary>
        /// Send a signed request.
        /// </summary>
        /// <param name="keys">Keys.</param>
        /// <param name="method">Method.</param>
        /// <param name="pathAndQuery">Path with an optional query.</param>
        /// <param name="body">JSON body, or null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Response; dispose it.</returns>
        public Task<HttpResponseMessage> SignedAsync(ServerRegisterResponse keys, HttpMethod method, string pathAndQuery, string? body = null, CancellationToken token = default)
        {
            return SignedAsync(keys.AccessKey, keys.SecretKey, method, pathAndQuery, body, token);
        }

        /// <summary>
        /// Send a request signed with the given keys.
        /// </summary>
        /// <param name="accessKey">Access key.</param>
        /// <param name="secretKey">Secret key.</param>
        /// <param name="method">Method.</param>
        /// <param name="pathAndQuery">Path with an optional query.</param>
        /// <param name="body">JSON body, or null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Response; dispose it.</returns>
        public Task<HttpResponseMessage> SignedAsync(string accessKey, string secretKey, HttpMethod method, string pathAndQuery, string? body = null, CancellationToken token = default)
        {
            HttpRequestMessage request = Signed(accessKey, secretKey, method, pathAndQuery, body, DateTime.UtcNow, NewNonce());
            return Http.SendAsync(request, token);
        }

        /// <summary>
        /// Build a signed request without sending it, so a test can change it.
        /// </summary>
        /// <param name="accessKey">Access key.</param>
        /// <param name="secretKey">Secret key.</param>
        /// <param name="method">Method.</param>
        /// <param name="pathAndQuery">Path with an optional query.</param>
        /// <param name="body">JSON body, or null.</param>
        /// <param name="whenUtc">Signing time.</param>
        /// <param name="nonce">Nonce.</param>
        /// <returns>Request.</returns>
        public HttpRequestMessage Signed(string accessKey, string secretKey, HttpMethod method, string pathAndQuery, string? body, DateTime whenUtc, string nonce)
        {
            int question = pathAndQuery.IndexOf('?');
            string path = question < 0 ? pathAndQuery : pathAndQuery.Substring(0, question);
            string? query = question < 0 ? null : pathAndQuery.Substring(question + 1);
            byte[]? bytes = body == null ? null : Encoding.UTF8.GetBytes(body);
            string date = whenUtc.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'");
            string signature = RequestSignature.Sign(secretKey, RequestSignature.Canonicalize(method.Method, path, query, date, nonce, bytes));
            HttpRequestMessage request = Request(method, pathAndQuery, body);
            request.Headers.TryAddWithoutValidation(Constants.AccessKeyHeader, accessKey);
            request.Headers.TryAddWithoutValidation(Constants.DateHeader, date);
            request.Headers.TryAddWithoutValidation(Constants.NonceHeader, nonce);
            request.Headers.TryAddWithoutValidation(Constants.SignatureHeader, signature);
            return request;
        }

        /// <summary>
        /// Send a request with the admin key.
        /// </summary>
        /// <param name="method">Method.</param>
        /// <param name="pathAndQuery">Path with an optional query.</param>
        /// <param name="body">JSON body, or null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Response; dispose it.</returns>
        public Task<HttpResponseMessage> AdminAsync(HttpMethod method, string pathAndQuery, string? body = null, CancellationToken token = default)
        {
            return SendAsync(method, pathAndQuery, body, Constants.AdminKeyHeader, AdminKey, token);
        }

        /// <summary>
        /// Send a request with one optional header.
        /// </summary>
        /// <param name="method">Method.</param>
        /// <param name="pathAndQuery">Path with an optional query.</param>
        /// <param name="body">JSON body, or null.</param>
        /// <param name="header">Header name, or null.</param>
        /// <param name="value">Header value.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Response; dispose it.</returns>
        public Task<HttpResponseMessage> SendAsync(HttpMethod method, string pathAndQuery, string? body, string? header, string? value, CancellationToken token = default)
        {
            HttpRequestMessage request = Request(method, pathAndQuery, body);
            if (header != null) request.Headers.TryAddWithoutValidation(header, value);
            return Http.SendAsync(request, token);
        }

        /// <summary>
        /// Read a JSON body.
        /// </summary>
        /// <typeparam name="T">Type.</typeparam>
        /// <param name="json">JSON.</param>
        /// <returns>Value.</returns>
        public static T Read<T>(string json) where T : class
        {
            return RelaySerializer.Deserialize<T>(json) ?? throw new InvalidDataException("Empty body.");
        }

        /// <summary>
        /// Read a response body and check its status.
        /// </summary>
        /// <typeparam name="T">Type.</typeparam>
        /// <param name="response">Response; disposed here.</param>
        /// <param name="status">Expected status.</param>
        /// <param name="what">What the call was.</param>
        /// <returns>Value.</returns>
        public static async Task<T> ReadAsync<T>(HttpResponseMessage response, int status, string what) where T : class
        {
            using (response)
            {
                string text = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                Check.Equal(status, (int)response.StatusCode, what + " status (" + text + ")");
                return Read<T>(text);
            }
        }

        /// <summary>
        /// Check a response's status and error code.
        /// </summary>
        /// <param name="response">Response; disposed here.</param>
        /// <param name="status">Expected status.</param>
        /// <param name="error">Expected error code, or null to skip.</param>
        /// <param name="what">What the call was.</param>
        /// <returns>Error body.</returns>
        public static async Task<ApiErrorResponse> ErrorAsync(HttpResponseMessage response, int status, string? error, string what)
        {
            ApiErrorResponse body = await ReadAsync<ApiErrorResponse>(response, status, what).ConfigureAwait(false);
            if (error != null) Check.Equal(error, body.Error.ToString(), what + " error code");
            return body;
        }

        /// <summary>
        /// Check a status and dispose the response.
        /// </summary>
        /// <param name="response">Response.</param>
        /// <param name="status">Expected status.</param>
        /// <param name="what">What the call was.</param>
        /// <returns>Task.</returns>
        public static async Task StatusAsync(HttpResponseMessage response, int status, string what)
        {
            using (response)
            {
                string text = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                Check.Equal(status, (int)response.StatusCode, what + " status (" + text + ")");
            }
        }

        /// <summary>
        /// A new nonce.
        /// </summary>
        /// <returns>Nonce.</returns>
        public static string NewNonce()
        {
            return Convert.ToBase64String(Guid.NewGuid().ToByteArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        /// <summary>
        /// JSON for a value.
        /// </summary>
        /// <param name="value">Value.</param>
        /// <returns>JSON.</returns>
        public static string Json(object value)
        {
            return RelaySerializer.Serialize(value, false);
        }

        /// <summary>
        /// Wait for the audit trail to be written.
        /// </summary>
        /// <returns>Task.</returns>
        public Task FlushAuditAsync()
        {
            return Relay.Context.Audit.FlushAsync(5000);
        }

        /// <summary>
        /// Stop the relay and the fake Expo.
        /// </summary>
        /// <returns>Task.</returns>
        public async ValueTask DisposeAsync()
        {
            Http.Dispose();
            try
            {
                await Relay.StopAsync().ConfigureAwait(false);
            }
            finally
            {
                Relay.Dispose();
                Expo.Dispose();
                _Logging.Dispose();
            }
        }

        #endregion

        #region Private-Methods

        private static HttpRequestMessage Request(HttpMethod method, string pathAndQuery, string? body)
        {
            HttpRequestMessage request = new HttpRequestMessage(method, pathAndQuery);
            if (body != null) request.Content = new StringContent(body, Encoding.UTF8, "application/json");
            return request;
        }

        #endregion
    }
}

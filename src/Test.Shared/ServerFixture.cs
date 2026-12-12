namespace Test.Shared
{
    using System;
    using System.IO;
    using System.Net;
    using System.Net.Http;
    using System.Net.Sockets;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Wink.Core.Cameras;
    using Wink.Core.Requests;
    using Wink.Core.Responses;
    using Wink.Core.Serialization;
    using Wink.Core.Settings;
    using Wink.Server;

    /// <summary>
    /// An in-process Wink server on 127.0.0.1 with a free port, SQLite in the test root.
    /// </summary>
    public sealed class ServerFixture : IDisposable
    {
        #region Public-Members

        /// <summary>
        /// First administrator's email address.
        /// </summary>
        public const string AdminEmail = "owner@example.com";

        /// <summary>
        /// First administrator's password.
        /// </summary>
        public const string AdminPassword = "correct horse battery";

        /// <summary>
        /// Server.
        /// </summary>
        public WinkServer Server { get; }

        /// <summary>
        /// Settings manager.
        /// </summary>
        public SettingsManager Settings { get; }

        /// <summary>
        /// HTTP client pointed at the server.
        /// </summary>
        public HttpClient Http { get; }

        /// <summary>
        /// The server's log file, so that a failed test can show what the server saw.
        /// </summary>
        public string LogFile { get; }

        #endregion

        #region Private-Members

        private static readonly SemaphoreSlim _SharedLock = new SemaphoreSlim(1, 1);
        private static string? _LastLogFile = null;
        private static ServerFixture? _Shared = null;

        #endregion

        #region Constructors-and-Factories

        private ServerFixture(WinkServer server, SettingsManager settings, string logFile)
        {
            Server = server;
            Settings = settings;
            LogFile = logFile;
            Http = new HttpClient { BaseAddress = new Uri(server.BaseUrl), Timeout = TimeSpan.FromMinutes(2) };
        }

        /// <summary>
        /// The shared fixture, started on first use.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Fixture.</returns>
        public static async Task<ServerFixture> SharedAsync(CancellationToken token)
        {
            await _SharedLock.WaitAsync(token).ConfigureAwait(false);
            try
            {
                if (_Shared == null) _Shared = await StartAsync(null, null, token).ConfigureAwait(false);
                return _Shared;
            }
            finally
            {
                _SharedLock.Release();
            }
        }

        /// <summary>
        /// Start a dedicated fixture.
        /// </summary>
        /// <param name="configure">Optional settings customization.</param>
        /// <param name="describer">Describes pictures, or null for the default.</param>
        /// <param name="token">Cancellation token.</param>
        /// <param name="defaultSignIn">True to keep the default first user.</param>
        /// <param name="discovery">Ports and limits for camera discovery, or null for the usual ones.</param>
        /// <returns>Fixture; dispose it when done.</returns>
        public static async Task<ServerFixture> StartAsync(Action<WinkSettings>? configure, IImageDescriber? describer, CancellationToken token, bool defaultSignIn = false, DiscoveryOptions? discovery = null)
        {
            WinkSettings settings = TestEnvironment.CreateSettings();
            settings.Rest.Port = FreePort();
            configure?.Invoke(settings);

            string file = Path.Combine(TestEnvironment.Root, "settings-" + Guid.NewGuid().ToString("N") + ".json");
            SettingsManager manager = new SettingsManager(settings, file);
            string logFile = Path.Combine(TestEnvironment.Root, "server-" + Guid.NewGuid().ToString("N") + ".log");
            LoggingModule logging = new LoggingModule(logFile, FileLoggingMode.SingleLogFile, false);
            _LastLogFile = logFile;

            WinkServer server = new WinkServer(manager, logging, describer, defaultSignIn ? name => null : ReadVariable, discovery);
            await server.StartAsync(token).ConfigureAwait(false);
            return new ServerFixture(server, manager, logFile);
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Send a request.
        /// </summary>
        /// <param name="method">Method.</param>
        /// <param name="path">Path.</param>
        /// <param name="key">Session token, "key:access:secret" for a credential, "admin" for the administrator key, or null.</param>
        /// <param name="body">JSON body object or raw string, or null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Response.</returns>
        public async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string? key, object? body, CancellationToken token)
        {
            using (HttpRequestMessage request = new HttpRequestMessage(method, path))
            {
                AddIdentity(request, key);
                if (body != null)
                {
                    string json = body is string s ? s : WinkSerializer.Serialize(body, false);
                    request.Content = new StringContent(json, Encoding.UTF8, "application/json");
                }

                return await Http.SendAsync(request, token).ConfigureAwait(false);
            }
        }

        /// <summary>
        /// Send a request and deserialize the JSON response.
        /// </summary>
        /// <typeparam name="T">Response type.</typeparam>
        /// <param name="method">Method.</param>
        /// <param name="path">Path.</param>
        /// <param name="key">Key, or null.</param>
        /// <param name="body">Body, or null.</param>
        /// <param name="expectedStatus">Expected status code.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Response body.</returns>
        /// <exception cref="InvalidOperationException">Thrown when the status differs or the body is empty.</exception>
        public async Task<T> JsonAsync<T>(HttpMethod method, string path, string? key, object? body, HttpStatusCode expectedStatus, CancellationToken token) where T : class
        {
            using (HttpResponseMessage response = await SendAsync(method, path, key, body, token).ConfigureAwait(false))
            {
                string text = await response.Content.ReadAsStringAsync(token).ConfigureAwait(false);
                if (response.StatusCode != expectedStatus)
                    throw new InvalidOperationException(method + " " + path + ": expected " + (int)expectedStatus + " but got " + (int)response.StatusCode + ": " + text);
                T? value = WinkSerializer.Deserialize<T>(text);
                if (value == null) throw new InvalidOperationException(method + " " + path + ": empty body.");
                return value;
            }
        }

        /// <summary>
        /// Send a request and check only its status.
        /// </summary>
        /// <param name="method">Method.</param>
        /// <param name="path">Path.</param>
        /// <param name="key">Identity, or null.</param>
        /// <param name="body">Body, or null.</param>
        /// <param name="expectedStatus">Expected status code.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Response text.</returns>
        /// <exception cref="InvalidOperationException">Thrown when the status differs.</exception>
        public async Task<string> ExpectAsync(HttpMethod method, string path, string? key, object? body, HttpStatusCode expectedStatus, CancellationToken token)
        {
            using (HttpResponseMessage response = await SendAsync(method, path, key, body, token).ConfigureAwait(false))
            {
                string text = await response.Content.ReadAsStringAsync(token).ConfigureAwait(false);
                if (response.StatusCode != expectedStatus) throw new InvalidOperationException(method + " " + path + ": expected " + (int)expectedStatus + " but got " + (int)response.StatusCode + ": " + text);
                return text;
            }
        }

        /// <summary>
        /// Sign in.
        /// </summary>
        /// <param name="email">Email address.</param>
        /// <param name="password">Password.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Session token.</returns>
        public async Task<string> SignInAsync(string email, string password, CancellationToken token)
        {
            TokenResponse response = await JsonAsync<TokenResponse>(HttpMethod.Post, "/v1.0/token", null, new TokenRequest { Email = email, Password = password }, HttpStatusCode.Created, token).ConfigureAwait(false);
            return response.Token;
        }

        /// <summary>
        /// Sign in as the first administrator.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Session token.</returns>
        public Task<string> AdminAsync(CancellationToken token)
        {
            return SignInAsync(AdminEmail, AdminPassword, token);
        }

        /// <summary>
        /// The last lines of the server's log, for the message of a failed check.
        /// </summary>
        /// <param name="count">Most lines to return.</param>
        /// <returns>Lines, one per line, or a note when there is no log.</returns>
        public string LogTail(int count = 20)
        {
            return ReadTail(LogFile, count);
        }

        /// <summary>
        /// The last lines of the log of the most recently started server, for a test that failed after its fixture ended.
        /// </summary>
        /// <param name="count">Most lines to return.</param>
        /// <returns>Lines, one per line, or a note when there is no log.</returns>
        public static string LastLogTail(int count = 40)
        {
            return _LastLogFile == null ? "(no server started)" : ReadTail(_LastLogFile, count);
        }

        /// <summary>
        /// Dispose.
        /// </summary>
        public void Dispose()
        {
            try
            {
                Server.StopAsync(CancellationToken.None).GetAwaiter().GetResult();
            }
            catch (Exception)
            {
            }

            Server.Dispose();
            Http.Dispose();
        }

        #endregion

        #region Private-Methods

        private static string ReadTail(string file, int count)
        {
            try
            {
                using (FileStream stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (StreamReader reader = new StreamReader(stream))
                {
                    string[] lines = reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries);
                    return String.Join("\n", lines, Math.Max(0, lines.Length - count), Math.Min(count, lines.Length));
                }
            }
            catch (IOException ex)
            {
                return "(no server log: " + ex.Message + ")";
            }
        }

        private static string? ReadVariable(string name)
        {
            return name == "WINK_ADMIN_EMAIL" ? AdminEmail : name == "WINK_ADMIN_PASSWORD" ? AdminPassword : null;
        }

        private static void AddIdentity(HttpRequestMessage request, string? key)
        {
            if (key == null) return;
            string[] parts = key.Split(':');
            if (parts.Length == 3 && parts[0] == "key")
            {
                request.Headers.Add("x-access-key", parts[1]);
                request.Headers.Add("x-secret-key", parts[2]);
            }
            else request.Headers.Add("Authorization", "Bearer " + key);
        }

        internal static int FreePort()
        {
            TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            return port;
        }

        #endregion
    }
}

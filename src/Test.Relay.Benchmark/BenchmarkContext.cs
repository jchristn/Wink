namespace Test.Relay.Benchmark
{
    using System;
    using System.IO;
    using System.Net;
    using System.Net.Http;
    using System.Threading;
    using Test.Relay.Benchmark.Client;

    /// <summary>
    /// What every command that talks to the bench stack shares: one pooled HTTP client to 127.0.0.1 with its connection limit
    /// and timeouts set explicitly, the stack's URLs, and where results go.
    /// Thread safety: the clients are safe for concurrent use.
    /// </summary>
    public sealed class BenchmarkContext : IDisposable
    {
        #region Public-Members

        /// <summary>
        /// Default relay URL: the bench stack's relay port.
        /// </summary>
        public const string DefaultRelayUrl = "http://127.0.0.1:39900";

        /// <summary>
        /// Default Expo stub URL: the bench stack's stub port.
        /// </summary>
        public const string DefaultStubUrl = "http://127.0.0.1:39901";

        /// <summary>
        /// Default Prometheus scrape URL of the relay.
        /// </summary>
        public const string DefaultMetricsUrl = "http://127.0.0.1:39966/metrics";

        /// <summary>
        /// The relay answers scrapes only for its configured Prometheus hostname, so scrapes carry this Host header.
        /// </summary>
        public const string DefaultMetricsHost = "wink-relay:9466";

        /// <summary>
        /// The bench stack's compose project name.
        /// </summary>
        public const string DefaultComposeProject = "wink-relay-bench";

        /// <summary>
        /// Bearer token the bench relay sends to the stub. Obviously not a real Expo token.
        /// </summary>
        public const string DefaultExpoToken = "wink-relay-benchmark-expo-token-not-for-production";

        /// <summary>
        /// Parsed command line.
        /// </summary>
        public BenchmarkArguments Arguments { get; }

        /// <summary>
        /// Cancelled by Ctrl+C.
        /// </summary>
        public CancellationToken Token { get; }

        /// <summary>
        /// Relay base URL.
        /// </summary>
        public string RelayUrl { get; }

        /// <summary>
        /// Stub base URL.
        /// </summary>
        public string StubUrl { get; }

        /// <summary>
        /// Relay Prometheus scrape URL. Empty to skip stage attribution.
        /// </summary>
        public string MetricsUrl { get; }

        /// <summary>
        /// Host header for scrapes.
        /// </summary>
        public string MetricsHost { get; }

        /// <summary>
        /// Compose project whose containers' image digests go into each report.
        /// </summary>
        public string ComposeProject { get; }

        /// <summary>
        /// Bearer token the relay is expected to send to Expo.
        /// </summary>
        public string ExpoToken { get; }

        /// <summary>
        /// Folder reports are written to.
        /// </summary>
        public string ResultsDirectory { get; }

        /// <summary>
        /// Run label, or null.
        /// </summary>
        public string? Label { get; }

        /// <summary>
        /// Repository root, or null when not run from inside the repository.
        /// </summary>
        public string? RepositoryRoot { get; }

        /// <summary>
        /// When true, the machine name is not written to the report (for committed baselines).
        /// </summary>
        public bool RedactMachine { get; }

        /// <summary>
        /// Connection limit per server of the pooled client.
        /// </summary>
        public int MaxConnections { get; }

        /// <summary>
        /// Timeout of one request in milliseconds.
        /// </summary>
        public int TimeoutMs { get; }

        /// <summary>
        /// Pooled connection lifetime in seconds.
        /// </summary>
        public int ConnectionLifetimeSeconds { get; }

        /// <summary>
        /// The one pooled HTTP client.
        /// </summary>
        public HttpClient Http { get; }

        /// <summary>
        /// Typed client for the relay.
        /// </summary>
        public RelayClient Relay { get; }

        /// <summary>
        /// Client for the stub's control routes.
        /// </summary>
        public StubClient Stub { get; }

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Read the shared options and create the pooled client.
        /// </summary>
        /// <param name="arguments">Command line.</param>
        /// <param name="token">Cancellation token.</param>
        /// <exception cref="ArgumentNullException">Thrown when arguments is null.</exception>
        /// <exception cref="UsageException">Thrown when an option is not valid.</exception>
        public BenchmarkContext(BenchmarkArguments arguments, CancellationToken token)
        {
            Arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));
            Token = token;
            RelayUrl = arguments.GetString("relay-url", DefaultRelayUrl).TrimEnd('/');
            StubUrl = arguments.GetString("stub-url", DefaultStubUrl).TrimEnd('/');
            MetricsUrl = arguments.GetString("metrics-url", DefaultMetricsUrl);
            MetricsHost = arguments.GetString("metrics-host", DefaultMetricsHost);
            ComposeProject = arguments.GetString("compose-project", DefaultComposeProject);
            ExpoToken = arguments.GetString("expo-token", Environment.GetEnvironmentVariable("WINK_RELAY_BENCH_EXPO_TOKEN") ?? DefaultExpoToken);
            Label = arguments.GetOptional("label");
            if (Label != null && !IsSafeLabel(Label)) throw new UsageException("--label may hold only letters, digits, '.', '_', and '-'.");
            RedactMachine = arguments.GetBool("redact-machine", false);
            MaxConnections = arguments.GetInt("max-connections", 512, 1, 65535);
            TimeoutMs = arguments.GetInt("timeout-ms", 30000, 1000, 600000);
            ConnectionLifetimeSeconds = arguments.GetInt("connection-lifetime", 120, 1, 3600);
            RepositoryRoot = RepositoryPaths.FindRoot();
            string? results = arguments.GetOptional("results-dir");
            if (results == null)
            {
                if (RepositoryRoot == null) throw new UsageException("Pass --results-dir, or run from inside the repository.");
                results = Path.Combine(RepositoryRoot, "benchmarks", "results");
            }

            ResultsDirectory = Path.GetFullPath(results);
            Directory.CreateDirectory(ResultsDirectory);

            SocketsHttpHandler handler = new SocketsHttpHandler
            {
                MaxConnectionsPerServer = MaxConnections,
                PooledConnectionLifetime = TimeSpan.FromSeconds(ConnectionLifetimeSeconds),
                PooledConnectionIdleTimeout = TimeSpan.FromSeconds(30),
                ConnectTimeout = TimeSpan.FromSeconds(5),
                AutomaticDecompression = DecompressionMethods.None,
                UseProxy = false
            };

            Http = new HttpClient(handler, true) { Timeout = TimeSpan.FromMilliseconds(TimeoutMs) };
            Relay = new RelayClient(Http, RelayUrl);
            Stub = new StubClient(Http, StubUrl);
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Release the client.
        /// </summary>
        public void Dispose()
        {
            Http.Dispose();
        }

        /// <summary>
        /// Whether a label is safe to use in a file name.
        /// </summary>
        /// <param name="label">Label.</param>
        /// <returns>True when safe.</returns>
        public static bool IsSafeLabel(string label)
        {
            if (String.IsNullOrEmpty(label) || label.Length > 64) return false;
            foreach (char c in label)
            {
                if (!Char.IsAsciiLetterOrDigit(c) && c != '.' && c != '_' && c != '-') return false;
            }

            return true;
        }

        #endregion
    }
}

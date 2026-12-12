namespace Wink.Core.Ai
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using SyslogLogging;
    using Wink.Core.Enums;
    using Wink.Core.Models;
    using Wink.Core.Responses;
    using Wink.Core.Security;
    using global::PolyPrompt.Auth;
    using global::PolyPrompt.Clients;
    using global::PolyPrompt.Models;

    /// <summary>
    /// Builds PolyPrompt clients from AI connections. Thread safety: safe for concurrent use.
    /// </summary>
    public class AiClientFactory
    {
        #region Public-Members

        /// <summary>
        /// Encrypted secrets.
        /// </summary>
        public AiSecretStore Secrets { get; }

        #endregion

        #region Private-Members

        // PolyPrompt logs the answers of providers, which can repeat a key. Its log goes nowhere.
        private static readonly LoggingModule _Silent = BuildSilent();

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="protector">Decrypts the secrets.</param>
        public AiClientFactory(SecretProtector protector)
        {
            Secrets = new AiSecretStore(protector);
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Build the client of an endpoint.
        /// </summary>
        /// <param name="connection">Connection.</param>
        /// <param name="timeoutMs">Request timeout in milliseconds.</param>
        /// <param name="capture">What the client remembers about its calls.</param>
        /// <returns>Client and credential; dispose it when done.</returns>
        /// <exception cref="ArgumentException">Thrown when the connection is a harness, or a value is missing or not valid.</exception>
        public AiEndpoint CreateEndpoint(AiConnection connection, int timeoutMs, CallDetailCapture capture = CallDetailCapture.None)
        {
            ArgumentNullException.ThrowIfNull(connection);
            AiProviderDefinition definition = AiProviderCatalog.Find(connection.Provider);
            Dictionary<string, string> secrets = Secrets.Read(connection);
            string? url = AiProviderCatalog.ValueOf(definition, connection.Fields, "Endpoint");
            string? key = secrets.GetValueOrDefault("ApiKey");
            string? auth = AiProviderCatalog.ValueOf(definition, connection.Fields, "Auth");

            // Only the OpenAI-compatible client reads AuthPlacement and ImageUrlStyle.
            ClientOptions options = new OpenAiCompatibleClientOptions
            {
                Logging = _Silent,
                TimeoutMs = timeoutMs,
                CallDetailCapture = capture,
                RedactCredentials = true,
                RedactMediaInCallDetails = true,
                AuthPlacement = PlacementOf(definition, connection),
                ImageUrlStyle = AiProviderCatalog.ValueOf(definition, connection.Fields, "ImageUrlStyle") == nameof(ImageUrlStyle.RemoteUrlOnly) ? ImageUrlStyle.RemoteUrlOnly : ImageUrlStyle.DataUrl
            };

            AiEndpoint endpoint;
            switch (connection.Provider)
            {
                case AiProviderEnum.OpenAi:
                    endpoint = new AiEndpoint(new OpenAiClient(Require(key, "ApiKey"), url, options));
                    break;
                case AiProviderEnum.OpenAiCompatible:
                    endpoint = new AiEndpoint(new OpenAiCompatibleClient(Require(url, "Endpoint"), key, options));
                    break;
                case AiProviderEnum.AzureOpenAi:
                    endpoint = new AiEndpoint(auth == "EntraToken"
                        ? new AzureOpenAiClient(Require(url, "Endpoint"), new StaticTokenCredential(Require(secrets.GetValueOrDefault("Token"), "Token")), options)
                        : new AzureOpenAiClient(Require(url, "Endpoint"), Require(key, "ApiKey"), options));
                    break;
                case AiProviderEnum.Anthropic:
                    endpoint = new AiEndpoint(new AnthropicClient(Require(key, "ApiKey"), url, options)
                    {
                        AnthropicVersion = Field(definition, connection, "AnthropicVersion"),
                        WorkspaceId = AiProviderCatalog.ValueOf(definition, connection.Fields, "WorkspaceId")
                    });
                    break;
                case AiProviderEnum.Gemini:
                    endpoint = new AiEndpoint(new GeminiClient(Require(key, "ApiKey"), url, options));
                    break;
                case AiProviderEnum.VertexAi:
                    string region = Field(definition, connection, "Region");
                    if (url == null && region == "global") url = "https://aiplatform.googleapis.com"; // The global region has no regional host.
                    ICredentialProvider google = auth == "ApplicationDefault" ? new AdcCredential()
                        : auth == "Token" ? new StaticTokenCredential(Require(secrets.GetValueOrDefault("Token"), "Token"))
                        : ServiceAccountCredential.FromJson(Require(secrets.GetValueOrDefault("ServiceAccountJson"), "ServiceAccountJson"));
                    endpoint = new AiEndpoint(new VertexAiClient(Field(definition, connection, "Project"), region, google, url, options), google as IDisposable);
                    break;
                case AiProviderEnum.Bedrock:
                    string awsRegion = Field(definition, connection, "Region");
                    IAwsCredentialProvider aws = auth == "Environment" ? new EnvironmentAwsCredential(awsRegion)
                        : new StaticAwsCredential(Require(secrets.GetValueOrDefault("AccessKeyId"), "AccessKeyId"), Require(secrets.GetValueOrDefault("SecretAccessKey"), "SecretAccessKey"), awsRegion, secrets.GetValueOrDefault("SessionToken"));
                    endpoint = new AiEndpoint(new BedrockClient(awsRegion, aws, url, options));
                    break;
                case AiProviderEnum.XAi:
                    endpoint = new AiEndpoint(new XAiClient(Require(key, "ApiKey"), url, options));
                    break;
                case AiProviderEnum.Ollama:
                    endpoint = new AiEndpoint(new OllamaClient(Require(url, "Endpoint"), key, options));
                    break;
                case AiProviderEnum.OllamaCloud:
                    endpoint = new AiEndpoint(new OllamaCloudClient(Require(key, "ApiKey"), url, options));
                    break;
                case AiProviderEnum.Cohere:
                    endpoint = new AiEndpoint(new CohereClient(Require(key, "ApiKey"), url, options));
                    break;
                case AiProviderEnum.VoyageAi:
                    endpoint = new AiEndpoint(new VoyageAiClient(Require(key, "ApiKey"), url, options));
                    break;
                case AiProviderEnum.Tei:
                    endpoint = new AiEndpoint(new TeiClient(Require(url, "Endpoint"), key, options));
                    break;
                case AiProviderEnum.TypeSafe:
                    endpoint = new AiEndpoint(new TypeSafeClient(Require(key, "ApiKey"), url, options));
                    break;
                default:
                    throw new ArgumentException(definition.Name + " is a harness, not an endpoint.", nameof(connection));
            }

            if (!String.IsNullOrWhiteSpace(connection.Model)) UseModel(endpoint.Client.Defaults, connection.Model.Trim());
            return endpoint;
        }

        /// <summary>
        /// Build the client of a harness.
        /// </summary>
        /// <param name="connection">Connection.</param>
        /// <param name="timeoutMs">Timeout of each run in milliseconds.</param>
        /// <returns>Client; dispose it when done.</returns>
        /// <exception cref="ArgumentException">Thrown when the connection is an endpoint, or a value is not valid.</exception>
        public CliAgentClientBase CreateHarness(AiConnection connection, int timeoutMs)
        {
            ArgumentNullException.ThrowIfNull(connection);
            AiProviderDefinition definition = AiProviderCatalog.Find(connection.Provider);
            if (definition.Kind != AiConnectionKindEnum.Harness) throw new ArgumentException(definition.Name + " is an endpoint, not a harness.", nameof(connection));

            ClientOptions options = new ClientOptions { Logging = _Silent, TimeoutMs = timeoutMs, CallDetailCapture = CallDetailCapture.None, RedactCredentials = true };
            string executable = Field(definition, connection, "Executable");
            CliAgentClientBase client = connection.Provider switch
            {
                AiProviderEnum.ClaudeCode => new ClaudeCodeClient(executable, options),
                AiProviderEnum.Codex => new CodexClient(executable, options),
                AiProviderEnum.GeminiCli => new GeminiCliClient(executable, options),
                AiProviderEnum.CursorCli => new CursorClient(executable, options),
                AiProviderEnum.Mux => new MuxClient(executable, options) { Endpoint = AiProviderCatalog.ValueOf(definition, connection.Fields, "MuxEndpoint") },
                AiProviderEnum.Pi => new PiClient(executable, options),
                AiProviderEnum.OpenCode => new OpenCodeClient(executable, options),
                _ => throw new NotSupportedException("Harness " + connection.Provider + " is not supported.")
            };

            client.Model = String.IsNullOrWhiteSpace(connection.Model) ? null : connection.Model.Trim();
            client.PermissionMode = Enum.Parse<CliPermissionMode>(Field(definition, connection, "PermissionMode"));

            // Not the folder of the server: it can hold the settings file, and harnesses read files.
            client.WorkingDirectory = AiProviderCatalog.ValueOf(definition, connection.Fields, "WorkingDirectory") ?? Path.GetTempPath();

            // The harness must not see the keys of the server itself.
            foreach (DictionaryEntry variable in Environment.GetEnvironmentVariables())
            {
                string name = (string)variable.Key;
                if (name.StartsWith("WINK_", StringComparison.OrdinalIgnoreCase)) client.Environment[name] = null;
            }

            foreach (KeyValuePair<string, string> secret in Secrets.Read(connection).Where(s => s.Key.StartsWith(AiProviderCatalog.EnvironmentPrefix, StringComparison.Ordinal)))
            {
                client.Environment[secret.Key.Substring(AiProviderCatalog.EnvironmentPrefix.Length)] = secret.Value;
            }

            return client;
        }

        #endregion

        #region Private-Methods

        private static LoggingModule BuildSilent()
        {
            LoggingModule logging = new LoggingModule();
            logging.Servers = new List<SyslogServer>();
            logging.Settings.EnableConsole = false;
            return logging;
        }

        private static AuthPlacement PlacementOf(AiProviderDefinition definition, AiConnection connection)
        {
            string? placement = AiProviderCatalog.ValueOf(definition, connection.Fields, "AuthPlacement");
            if (placement == "Header") return AuthPlacement.Header(Field(definition, connection, "AuthName"));
            if (placement == "Query") return AuthPlacement.Query(Field(definition, connection, "AuthName"));
            return AuthPlacement.Bearer;
        }

        private static void UseModel(ClientDefaults defaults, string model)
        {
            if (defaults.Completion != null) defaults.Completion.Model = model;
            else if (defaults.Embedding != null) defaults.Embedding.Model = model;
            else if (defaults.Decision != null) defaults.Decision.Model = model;
        }

        private static string Field(AiProviderDefinition definition, AiConnection connection, string name)
        {
            return Require(AiProviderCatalog.ValueOf(definition, connection.Fields, name), name);
        }

        private static string Require(string? value, string name)
        {
            if (String.IsNullOrWhiteSpace(value)) throw new ArgumentException(name + " is missing. Edit the AI connection and enter it again.");
            return value;
        }

        #endregion
    }
}

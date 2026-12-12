namespace Wink.Core.Ai
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Wink.Core.Enums;
    using Wink.Core.Responses;
    using global::PolyPrompt.Clients;
    using global::PolyPrompt.Models;

    /// <summary>
    /// Every provider and harness that PolyPrompt supports, with the fields each one needs.
    /// Thread safety: immutable after construction; do not change the returned objects.
    /// </summary>
    public static class AiProviderCatalog
    {
        #region Public-Members

        /// <summary>
        /// Start of the name of a secret that is an environment variable for a harness.
        /// </summary>
        public const string EnvironmentPrefix = "env:";

        /// <summary>
        /// Capability of every harness. Harnesses take text only.
        /// </summary>
        public const string AgentCapability = "Agent";

        /// <summary>
        /// The catalog.
        /// </summary>
        public static AiCatalog Catalog { get; } = new AiCatalog { Providers = Build() };

        #endregion

        #region Public-Methods

        /// <summary>
        /// Find a provider.
        /// </summary>
        /// <param name="provider">Provider.</param>
        /// <returns>Definition.</returns>
        /// <exception cref="ArgumentException">Thrown when the provider is not known.</exception>
        public static AiProviderDefinition Find(AiProviderEnum provider)
        {
            return Catalog.Providers.Find(p => p.Provider == provider) ?? throw new ArgumentException("Provider is not known. Use one of: " + String.Join(", ", Enum.GetNames<AiProviderEnum>()) + ".");
        }

        /// <summary>
        /// Whether a field holds a secret.
        /// </summary>
        /// <param name="field">Field.</param>
        /// <returns>True for secrets.</returns>
        public static bool IsSecret(AiFieldDefinition field)
        {
            ArgumentNullException.ThrowIfNull(field);
            return field.Type == AiFieldTypeEnum.Secret || field.Type == AiFieldTypeEnum.SecretText;
        }

        /// <summary>
        /// The value of a field, or its default.
        /// </summary>
        /// <param name="definition">Provider.</param>
        /// <param name="fields">Values.</param>
        /// <param name="name">Field name.</param>
        /// <returns>Value, or null when there is neither a value nor a default.</returns>
        public static string? ValueOf(AiProviderDefinition definition, IReadOnlyDictionary<string, string> fields, string name)
        {
            ArgumentNullException.ThrowIfNull(definition);
            ArgumentNullException.ThrowIfNull(fields);
            string? value;
            if (fields.TryGetValue(name, out value) && !String.IsNullOrWhiteSpace(value)) return value;
            return definition.Fields.Find(f => f.Name == name)?.Default;
        }

        /// <summary>
        /// Whether a field applies, given the values of the other fields.
        /// </summary>
        /// <param name="definition">Provider.</param>
        /// <param name="fields">Values.</param>
        /// <param name="field">Field.</param>
        /// <returns>True when it applies.</returns>
        public static bool IsShown(AiProviderDefinition definition, IReadOnlyDictionary<string, string> fields, AiFieldDefinition field)
        {
            ArgumentNullException.ThrowIfNull(field);
            if (field.ShowWhenField == null || field.ShowWhenValue == null) return true;
            return field.ShowWhenValue.Split('|').Contains(ValueOf(definition, fields, field.ShowWhenField), StringComparer.Ordinal);
        }

        #endregion

        #region Private-Methods

        private static List<AiProviderDefinition> Build()
        {
            Capability text = Capability.Chat | Capability.ToolCalling | Capability.Generate;
            Capability openAi = text | Capability.Embed | Capability.Models | Capability.ImageInput | Capability.Transcribe;
            Capability ollama = text | Capability.Embed | Capability.Models | Capability.ImageInput;

            return new List<AiProviderDefinition>
            {
                Endpoint(AiProviderEnum.OpenAi, "OpenAI", openAi, Key(), Url("https://api.openai.com")),
                Endpoint(AiProviderEnum.OpenAiCompatible, "OpenAI compatible", openAi | Capability.AudioInput | Capability.VideoInput,
                    Url(null, true), Key(false),
                    Choice("AuthPlacement", "Where the key goes", "Bearer", "Header", "Query"),
                    When(Text("AuthName", "Name of the header or query parameter", true), "AuthPlacement", "Header|Query"),
                    Choice("ImageUrlStyle", "Pictures", nameof(ImageUrlStyle.DataUrl), nameof(ImageUrlStyle.RemoteUrlOnly))),
                Endpoint(AiProviderEnum.AzureOpenAi, "Azure OpenAI", openAi,
                    Url(null, true),
                    Choice("Auth", "Sign in with", "ApiKey", "EntraToken"),
                    When(Key(), "Auth", "ApiKey"),
                    When(Secret("Token", "Entra ID access token", true), "Auth", "EntraToken")),
                Endpoint(AiProviderEnum.Anthropic, "Anthropic", text | Capability.Models | Capability.ImageInput,
                    Key(), Url("https://api.anthropic.com"), Text("AnthropicVersion", "API version", false, "2023-06-01"), Text("WorkspaceId", "Workspace ID")),
                Endpoint(AiProviderEnum.Gemini, "Google Gemini", text | Capability.Embed | Capability.Models | Capability.ImageInput | Capability.AudioInput | Capability.VideoInput,
                    Key(), Url("https://generativelanguage.googleapis.com")),
                Endpoint(AiProviderEnum.VertexAi, "Google Vertex AI", text | Capability.Embed | Capability.ImageInput | Capability.AudioInput | Capability.VideoInput,
                    Text("Project", "Project ID", true), Text("Region", "Region", true, "us-central1"),
                    Choice("Auth", "Sign in with", "ServiceAccount", "ApplicationDefault", "Token"),
                    When(new AiFieldDefinition { Name = "ServiceAccountJson", Label = "Service account key (JSON)", Type = AiFieldTypeEnum.SecretText, Required = true }, "Auth", "ServiceAccount"),
                    When(Secret("Token", "Access token", true), "Auth", "Token"),
                    Url(null)),
                Endpoint(AiProviderEnum.Bedrock, "AWS Bedrock", text | Capability.Embed | Capability.Rerank | Capability.Models | Capability.ImageInput | Capability.VideoInput,
                    Text("Region", "Region", true, "us-east-1"),
                    Choice("Auth", "Sign in with", "Keys", "Environment"),
                    When(Secret("AccessKeyId", "Access key ID", true), "Auth", "Keys"),
                    When(Secret("SecretAccessKey", "Secret access key", true), "Auth", "Keys"),
                    When(Secret("SessionToken", "Session token"), "Auth", "Keys"),
                    Url(null)),
                Endpoint(AiProviderEnum.XAi, "xAI", text | Capability.Models | Capability.ImageInput, Key(), Url("https://api.x.ai")),
                Endpoint(AiProviderEnum.Ollama, "Ollama", ollama, Url("http://127.0.0.1:11434"), Key(false)),
                Endpoint(AiProviderEnum.OllamaCloud, "Ollama Cloud", ollama, Key(), Url("https://ollama.com")),
                Endpoint(AiProviderEnum.Cohere, "Cohere", text | Capability.Embed | Capability.Rerank | Capability.Classify | Capability.Models | Capability.ImageInput, Key(), Url("https://api.cohere.com")),
                Endpoint(AiProviderEnum.VoyageAi, "Voyage AI", Capability.Embed | Capability.Rerank, Key(), Url("https://api.voyageai.com")),
                Endpoint(AiProviderEnum.Tei, "Text Embeddings Inference", Capability.Embed | Capability.SparseEmbed | Capability.Rerank | Capability.Classify | Capability.Models, Url("http://127.0.0.1:8080"), Key(false)),
                Endpoint(AiProviderEnum.TypeSafe, "TypeSafe", Capability.Decide, Key(), Url(TypeSafeClient.DefaultEndpoint)),

                Harness(AiProviderEnum.ClaudeCode, "Claude Code", ClaudeCodeClient.DefaultExecutable, "ANTHROPIC_API_KEY", "CLAUDE_CODE_OAUTH_TOKEN", "ANTHROPIC_AUTH_TOKEN", "ANTHROPIC_BASE_URL"),
                Harness(AiProviderEnum.Codex, "Codex", CodexClient.DefaultExecutable, "CODEX_API_KEY", "OPENAI_API_KEY"),
                Harness(AiProviderEnum.GeminiCli, "Gemini CLI", GeminiCliClient.DefaultExecutable, "GEMINI_API_KEY", "GOOGLE_API_KEY", "GOOGLE_GENAI_USE_VERTEXAI", "GOOGLE_CLOUD_PROJECT", "GOOGLE_CLOUD_LOCATION"),
                Harness(AiProviderEnum.CursorCli, "Cursor CLI", CursorClient.DefaultExecutable, "CURSOR_API_KEY"),
                Mux(),
                Harness(AiProviderEnum.Pi, "Pi", PiClient.DefaultExecutable, "ANTHROPIC_API_KEY", "ANTHROPIC_OAUTH_TOKEN", "OPENAI_API_KEY", "GEMINI_API_KEY", "OPENROUTER_API_KEY"),
                Harness(AiProviderEnum.OpenCode, "OpenCode", OpenCodeClient.DefaultExecutable, "ANTHROPIC_API_KEY", "OPENAI_API_KEY", "GOOGLE_GENERATIVE_AI_API_KEY", "OPENROUTER_API_KEY", "OPENCODE_API_KEY")
            };
        }

        private static AiProviderDefinition Mux()
        {
            // The name of an endpoint in the configuration of Mux, not a URL.
            AiProviderDefinition mux = Harness(AiProviderEnum.Mux, "Mux", MuxClient.DefaultExecutable, "OPENAI_API_KEY", "ANTHROPIC_API_KEY");
            mux.Fields.Insert(1, Text("MuxEndpoint", "Mux endpoint name"));
            return mux;
        }

        private static AiProviderDefinition Endpoint(AiProviderEnum provider, string name, Capability capabilities, params AiFieldDefinition[] fields)
        {
            return new AiProviderDefinition
            {
                Provider = provider,
                Name = name,
                Kind = AiConnectionKindEnum.Endpoint,
                Capabilities = capabilities.ToString().Split(", ").ToList(),
                Fields = fields.ToList()
            };
        }

        private static AiProviderDefinition Harness(AiProviderEnum provider, string name, string executable, params string[] variables)
        {
            List<AiFieldDefinition> fields = new List<AiFieldDefinition>
            {
                Text("Executable", "Program", false, executable),
                Text("WorkingDirectory", "Working folder on the server"),
                Choice("PermissionMode", "What it may do", Enum.GetNames<CliPermissionMode>())
            };
            fields.AddRange(variables.Select(v => Secret(EnvironmentPrefix + v, v)));
            return new AiProviderDefinition { Provider = provider, Name = name, Kind = AiConnectionKindEnum.Harness, Capabilities = new List<string> { AgentCapability }, Fields = fields };
        }

        private static AiFieldDefinition Text(string name, string label, bool required = false, string? value = null)
        {
            return new AiFieldDefinition { Name = name, Label = label, Type = AiFieldTypeEnum.Text, Required = required, Default = value };
        }

        private static AiFieldDefinition Url(string? value, bool required = false)
        {
            return new AiFieldDefinition { Name = "Endpoint", Label = "URL", Type = AiFieldTypeEnum.Url, Required = required, Default = value };
        }

        private static AiFieldDefinition Key(bool required = true)
        {
            return Secret("ApiKey", "API key", required);
        }

        private static AiFieldDefinition Secret(string name, string label, bool required = false)
        {
            return new AiFieldDefinition { Name = name, Label = label, Type = AiFieldTypeEnum.Secret, Required = required };
        }

        // The first option is the default.
        private static AiFieldDefinition Choice(string name, string label, params string[] options)
        {
            return new AiFieldDefinition { Name = name, Label = label, Type = AiFieldTypeEnum.Choice, Default = options[0], Options = options.ToList() };
        }

        private static AiFieldDefinition When(AiFieldDefinition field, string other, string value)
        {
            field.ShowWhenField = other;
            field.ShowWhenValue = value;
            return field;
        }

        #endregion
    }
}

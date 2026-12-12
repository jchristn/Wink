namespace Wink.Core.Cameras
{
    using System;
    using System.Collections.Generic;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Enums;
    using Wink.Core.Exceptions;
    using Wink.Core.Settings;
    using global::PolyPrompt.Clients;
    using global::PolyPrompt.Models;
    using global::PolyPrompt.Options;

    /// <summary>
    /// Describes pictures through PolyPrompt, which speaks to every supported provider.
    /// </summary>
    public class PolyPromptImageDescriber : IImageDescriber
    {
        #region Public-Methods

        /// <inheritdoc />
        public async Task<string> DescribeAsync(AnalysisSettings settings, byte[] jpeg, string context, CancellationToken token = default)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            if (jpeg == null) throw new ArgumentNullException(nameof(jpeg));

            using (ProviderClientBase client = Build(settings))
            {
                List<ChatMessage> messages = new List<ChatMessage>
                {
                    ChatMessage.System(settings.Prompt),
                    ChatMessage.User(new List<ContentPart> { ContentPart.FromText(context), ContentPart.Image(jpeg, "image/jpeg") })
                };
                CompletionOptions options = new CompletionOptions { Model = settings.Model, MaxTokens = settings.MaxOutputTokens };

                ChatStreamingResponse response = await client.ChatStreamingAsync(messages, options, token).ConfigureAwait(false);
                if (!response.Success) throw new WinkException("The model endpoint refused the request: " + (response.Error ?? "no detail given") + ".");

                StringBuilder text = new StringBuilder();
                await foreach (ChatStreamingChunk chunk in response.Chunks.ConfigureAwait(false))
                {
                    if (!String.IsNullOrEmpty(chunk.Text)) text.Append(chunk.Text);
                }

                string result = text.ToString().Trim();
                if (result.Length < 1) throw new WinkException("The model returned an empty description." + (response.StreamError == null ? String.Empty : " " + response.StreamError));
                return result;
            }
        }

        #endregion

        #region Private-Methods

        private static ProviderClientBase Build(AnalysisSettings settings)
        {
            ClientOptions options = new ClientOptions
            {
                TimeoutMs = settings.TimeoutMs,
                CallDetailCapture = CallDetailCapture.None,
                RedactCredentials = true,
                RedactMediaInCallDetails = true
            };
            string? url = String.IsNullOrWhiteSpace(settings.Endpoint) ? null : settings.Endpoint.Trim();
            string? key = String.IsNullOrWhiteSpace(settings.ApiKey) ? null : settings.ApiKey.Trim();

            switch (settings.Provider)
            {
                case ProviderTypeEnum.Ollama:
                    return url == null ? new OllamaClient(apiKey: key, options: options) : new OllamaClient(url, key, options);
                case ProviderTypeEnum.OllamaCloud:
                    return new OllamaCloudClient(Require(key, "ApiKey"), url, options);
                case ProviderTypeEnum.OpenAi:
                    return new OpenAiClient(Require(key, "ApiKey"), url, options);
                case ProviderTypeEnum.OpenAiCompatible:
                    return new OpenAiCompatibleClient(Require(url, "Endpoint"), key, options);
                case ProviderTypeEnum.AzureOpenAi:
                    return new AzureOpenAiClient(Require(url, "Endpoint"), Require(key, "ApiKey"), options);
                case ProviderTypeEnum.Anthropic:
                    return new AnthropicClient(Require(key, "ApiKey"), url, options);
                case ProviderTypeEnum.Gemini:
                    return new GeminiClient(Require(key, "ApiKey"), url, options);
                case ProviderTypeEnum.XAi:
                    return new XAiClient(Require(key, "ApiKey"), url, options);
                case ProviderTypeEnum.Cohere:
                    return new CohereClient(Require(key, "ApiKey"), url, options);
                default:
                    throw new NotSupportedException("Provider " + settings.Provider + " is not supported.");
            }
        }

        private static string Require(string? value, string name)
        {
            if (value == null) throw new ArgumentException("Set Analysis." + name + " in settings for this provider.");
            return value;
        }

        #endregion
    }
}

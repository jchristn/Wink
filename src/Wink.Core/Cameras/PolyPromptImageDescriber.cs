namespace Wink.Core.Cameras
{
    using System;
    using System.Collections.Generic;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Ai;
    using Wink.Core.Exceptions;
    using Wink.Core.Models;
    using Wink.Core.Security;
    using Wink.Core.Settings;
    using global::PolyPrompt.Models;

    /// <summary>
    /// Describes pictures through PolyPrompt, which speaks to every supported provider.
    /// </summary>
    public class PolyPromptImageDescriber : IImageDescriber
    {
        #region Private-Members

        private readonly AiClientFactory _Clients;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="protector">Decrypts the secrets of connections.</param>
        public PolyPromptImageDescriber(SecretProtector protector)
        {
            _Clients = new AiClientFactory(protector);
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public async Task<string> DescribeAsync(AiConnection connection, AnalysisSettings settings, byte[] jpeg, string context, CancellationToken token = default)
        {
            if (connection == null) throw new ArgumentNullException(nameof(connection));
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            if (jpeg == null) throw new ArgumentNullException(nameof(jpeg));
            if (!AiProviderCatalog.Find(connection.Provider).Capabilities.Contains(nameof(Capability.ImageInput)))
                throw new WinkException("The AI connection " + connection.Name + " cannot read pictures. Choose another one in settings.");

            try
            {
                using (AiEndpoint endpoint = _Clients.CreateEndpoint(connection, settings.TimeoutMs))
                {
                    List<ChatMessage> messages = new List<ChatMessage>
                    {
                        ChatMessage.System(settings.Prompt),
                        ChatMessage.User(new List<ContentPart> { ContentPart.FromText(context), ContentPart.Image(jpeg, "image/jpeg") })
                    };
                    CompletionOptions options = new CompletionOptions { MaxTokens = settings.MaxOutputTokens };
                    if (!String.IsNullOrWhiteSpace(settings.Model)) options.Model = settings.Model.Trim();
                    if (options.Model == null && endpoint.Client.Defaults.Completion?.Model == null) throw new WinkException("The AI connection " + connection.Name + " has no model. Enter one.");

                    ChatStreamingResponse response = await endpoint.Client.ChatStreamingAsync(messages, options, token).ConfigureAwait(false);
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
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Providers can repeat a key in their answer, and the caller logs this message.
                throw new WinkException(_Clients.Secrets.Redact(connection, ex.Message));
            }
        }

        #endregion
    }
}

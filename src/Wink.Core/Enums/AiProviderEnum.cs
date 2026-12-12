namespace Wink.Core.Enums
{
    /// <summary>
    /// Everything PolyPrompt can talk to.
    /// </summary>
    public enum AiProviderEnum
    {
        /// <summary>
        /// OpenAI.
        /// </summary>
        OpenAi,

        /// <summary>
        /// Any server with the OpenAI Chat Completions API, such as vLLM, LM Studio, or OpenRouter.
        /// </summary>
        OpenAiCompatible,

        /// <summary>
        /// Azure OpenAI.
        /// </summary>
        AzureOpenAi,

        /// <summary>
        /// Anthropic.
        /// </summary>
        Anthropic,

        /// <summary>
        /// Google Gemini.
        /// </summary>
        Gemini,

        /// <summary>
        /// Google Vertex AI.
        /// </summary>
        VertexAi,

        /// <summary>
        /// AWS Bedrock.
        /// </summary>
        Bedrock,

        /// <summary>
        /// xAI.
        /// </summary>
        XAi,

        /// <summary>
        /// Ollama on your own computer.
        /// </summary>
        Ollama,

        /// <summary>
        /// Ollama Cloud.
        /// </summary>
        OllamaCloud,

        /// <summary>
        /// Cohere.
        /// </summary>
        Cohere,

        /// <summary>
        /// Voyage AI.
        /// </summary>
        VoyageAi,

        /// <summary>
        /// Hugging Face Text Embeddings Inference.
        /// </summary>
        Tei,

        /// <summary>
        /// TypeSafe.
        /// </summary>
        TypeSafe,

        /// <summary>
        /// Claude Code.
        /// </summary>
        ClaudeCode,

        /// <summary>
        /// Codex CLI.
        /// </summary>
        Codex,

        /// <summary>
        /// Gemini CLI.
        /// </summary>
        GeminiCli,

        /// <summary>
        /// Cursor CLI.
        /// </summary>
        CursorCli,

        /// <summary>
        /// Mux.
        /// </summary>
        Mux,

        /// <summary>
        /// Pi.
        /// </summary>
        Pi,

        /// <summary>
        /// OpenCode.
        /// </summary>
        OpenCode
    }
}

namespace Wink.Core.Responses
{
    using System;
    using System.Collections.Generic;
    using Wink.Core.Enums;

    /// <summary>
    /// A provider that an AI connection can use.
    /// </summary>
    public class AiProviderDefinition
    {
        #region Public-Members

        /// <summary>
        /// Provider.
        /// </summary>
        public AiProviderEnum Provider { get; set; } = AiProviderEnum.Ollama;

        /// <summary>
        /// Name to show.
        /// </summary>
        public string Name { get; set; } = String.Empty;

        /// <summary>
        /// Endpoint or harness.
        /// </summary>
        public AiConnectionKindEnum Kind { get; set; } = AiConnectionKindEnum.Endpoint;

        /// <summary>
        /// What it can do, as PolyPrompt reports it. Empty for a harness.
        /// </summary>
        public List<string> Capabilities { get; set; } = new List<string>();

        /// <summary>
        /// Fields to fill in.
        /// </summary>
        public List<AiFieldDefinition> Fields { get; set; } = new List<AiFieldDefinition>();

        #endregion
    }
}

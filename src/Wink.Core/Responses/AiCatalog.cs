namespace Wink.Core.Responses
{
    using System.Collections.Generic;

    /// <summary>
    /// Every provider PolyPrompt supports.
    /// </summary>
    public class AiCatalog
    {
        #region Public-Members

        /// <summary>
        /// Providers.
        /// </summary>
        public List<AiProviderDefinition> Providers { get; set; } = new List<AiProviderDefinition>();

        #endregion
    }
}

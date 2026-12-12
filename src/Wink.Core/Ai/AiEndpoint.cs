namespace Wink.Core.Ai
{
    using System;
    using global::PolyPrompt.Clients;

    /// <summary>
    /// A PolyPrompt client with the credential it uses. Dispose it to release both.
    /// </summary>
    public sealed class AiEndpoint : IDisposable
    {
        /// <summary>
        /// Client.
        /// </summary>
        public ProviderClientBase Client { get; }

        private readonly IDisposable? _Credential;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="client">Client.</param>
        /// <param name="credential">Credential to dispose with the client, or null.</param>
        public AiEndpoint(ProviderClientBase client, IDisposable? credential = null)
        {
            Client = client ?? throw new ArgumentNullException(nameof(client));
            _Credential = credential;
        }

        /// <summary>
        /// Dispose.
        /// </summary>
        public void Dispose()
        {
            Client.Dispose();
            _Credential?.Dispose();
        }
    }
}

namespace Wink.Core.Enums
{
    /// <summary>
    /// How an AI connection is reached.
    /// </summary>
    public enum AiConnectionKindEnum
    {
        /// <summary>
        /// A model provider reached over HTTP.
        /// </summary>
        Endpoint,

        /// <summary>
        /// An agent program that runs on the server.
        /// </summary>
        Harness
    }
}

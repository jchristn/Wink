namespace Wink.Relay.Core.Services
{
    using Wink.Relay.Core.Models;
    using Wink.Relay.Core.Responses;

    /// <summary>
    /// A new server and what to tell it once.
    /// </summary>
    public class ServerRegistration
    {
        /// <summary>
        /// The stored server.
        /// </summary>
        public RegisteredServer Server { get; set; } = new RegisteredServer();

        /// <summary>
        /// The answer, with the secret key.
        /// </summary>
        public ServerRegisterResponse Response { get; set; } = new ServerRegisterResponse();
    }
}

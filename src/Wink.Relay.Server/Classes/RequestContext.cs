namespace Wink.Relay.Server.Classes
{
    using System;
    using Wink.Relay.Core.Enums;
    using Wink.Relay.Core.Models;

    /// <summary>
    /// What the relay knows about a request and who sent it.
    /// </summary>
    public class RequestContext
    {
        #region Public-Members

        /// <summary>
        /// Request identifier, echoed in the x-request-id header.
        /// </summary>
        public string RequestId { get; set; } = String.Empty;

        /// <summary>
        /// When the request arrived.
        /// </summary>
        public DateTime ReceivedUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Caller address.
        /// </summary>
        public string? SourceIp { get; set; } = null;

        /// <summary>
        /// HTTP method.
        /// </summary>
        public string? Method { get; set; } = null;

        /// <summary>
        /// HTTP path.
        /// </summary>
        public string? Path { get; set; } = null;

        /// <summary>
        /// True once the caller has proved its identity.
        /// </summary>
        public bool IsAuthenticated { get; set; } = false;

        /// <summary>
        /// Kind of caller.
        /// </summary>
        public PrincipalTypeEnum PrincipalType { get; set; } = PrincipalTypeEnum.Anonymous;

        /// <summary>
        /// Caller identifier: a server identifier, or "admin".
        /// </summary>
        public string? PrincipalId { get; set; } = null;

        /// <summary>
        /// Caller name, for people to read.
        /// </summary>
        public string? PrincipalName { get; set; } = null;

        /// <summary>
        /// The calling server, for signed requests.
        /// </summary>
        public RegisteredServer? Server { get; set; } = null;

        #endregion
    }
}

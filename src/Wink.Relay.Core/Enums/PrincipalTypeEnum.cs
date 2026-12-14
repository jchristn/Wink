namespace Wink.Relay.Core.Enums
{
    /// <summary>
    /// Kind of caller.
    /// </summary>
    public enum PrincipalTypeEnum
    {
        /// <summary>
        /// A caller that has not authenticated.
        /// </summary>
        Anonymous,

        /// <summary>
        /// A registered Wink server, with a signed request.
        /// </summary>
        Server,

        /// <summary>
        /// The publisher, with the admin key.
        /// </summary>
        Admin
    }
}

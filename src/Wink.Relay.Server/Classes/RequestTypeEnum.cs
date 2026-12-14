namespace Wink.Relay.Server.Classes
{
    /// <summary>
    /// Who may call a route.
    /// </summary>
    public enum RequestTypeEnum
    {
        /// <summary>
        /// Anyone.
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

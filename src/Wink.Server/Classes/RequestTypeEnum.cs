namespace Wink.Server.Classes
{
    /// <summary>
    /// Who may call a route. Wink has no roles: everyone who signs in can do everything.
    /// </summary>
    public enum RequestTypeEnum
    {
        /// <summary>
        /// Anyone, without signing in.
        /// </summary>
        Anonymous,

        /// <summary>
        /// Anyone who has signed in.
        /// </summary>
        Authenticated
    }
}

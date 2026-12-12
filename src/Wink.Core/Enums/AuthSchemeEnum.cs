namespace Wink.Core.Enums
{
    /// <summary>
    /// How the caller signed in.
    /// </summary>
    public enum AuthSchemeEnum
    {
        /// <summary>
        /// Not signed in.
        /// </summary>
        None,

        /// <summary>
        /// Email address and password.
        /// </summary>
        Password,

        /// <summary>
        /// Access key and secret key.
        /// </summary>
        AccessKeySecret,

        /// <summary>
        /// Session token.
        /// </summary>
        SessionToken
    }
}

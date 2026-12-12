namespace Wink.Core.Requests
{
    /// <summary>
    /// Sign-in details. The same values may be sent as headers instead.
    /// </summary>
    public class TokenRequest
    {
        /// <summary>
        /// Email address.
        /// </summary>
        public string? Email { get; set; } = null;

        /// <summary>
        /// Password.
        /// </summary>
        public string? Password { get; set; } = null;

        /// <summary>
        /// Access key, instead of an email address.
        /// </summary>
        public string? AccessKey { get; set; } = null;

        /// <summary>
        /// Secret key, instead of a password.
        /// </summary>
        public string? SecretKey { get; set; } = null;
    }
}

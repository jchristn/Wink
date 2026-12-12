namespace Wink.Core.Responses
{
    using System;
    using Wink.Core.Models;

    /// <summary>
    /// A new credential. The secret key is shown only here.
    /// </summary>
    public class CredentialCreateResponse
    {
        /// <summary>
        /// Credential.
        /// </summary>
        public Credential Credential { get; set; } = new Credential();

        /// <summary>
        /// Secret key. Store it now: it cannot be read again.
        /// </summary>
        public string SecretKey { get; set; } = String.Empty;
    }
}

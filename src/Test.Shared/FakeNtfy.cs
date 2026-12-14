namespace Test.Shared
{
    using System;

    /// <summary>
    /// A fake ntfy server. It refuses requests without the access token it is given, as a protected ntfy topic does.
    /// </summary>
    public sealed class FakeNtfy : FakeReceiver
    {
        /// <summary>
        /// Access token that it requires as a bearer token, or null for an open server.
        /// </summary>
        public string? AccessToken { get; set; } = null;

        /// <inheritdoc />
        protected override int Status(FakeRequest request)
        {
            if (AccessToken != null && !String.Equals(request.Header("Authorization"), "Bearer " + AccessToken, StringComparison.Ordinal)) return 401;
            return base.Status(request);
        }
    }
}

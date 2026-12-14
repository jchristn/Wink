namespace Wink.Relay.Core.Services
{
    /// <summary>
    /// Purposes for <see cref="Wink.Relay.Core.Security.SecretProtector"/>. Each has its own derived key.
    /// </summary>
    public static class SecretPurposes
    {
        /// <summary>
        /// Expo push tokens.
        /// </summary>
        public const string PushToken = "device-push-token";

        /// <summary>
        /// Secret keys of registered servers.
        /// </summary>
        public const string ServerSecret = "server-secret-key";
    }
}

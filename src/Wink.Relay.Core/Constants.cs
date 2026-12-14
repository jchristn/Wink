namespace Wink.Relay.Core
{
    /// <summary>
    /// Values shared by the relay.
    /// </summary>
    public static class Constants
    {
        /// <summary>
        /// Product name.
        /// </summary>
        public const string ProductName = "Wink relay";

        /// <summary>
        /// JSON content type.
        /// </summary>
        public const string JsonContentType = "application/json";

        /// <summary>
        /// Identifier prefix of registered servers.
        /// </summary>
        public const string ServerIdPrefix = "srv_";

        /// <summary>
        /// Identifier prefix of devices.
        /// </summary>
        public const string DeviceIdPrefix = "rdv_";

        /// <summary>
        /// Identifier prefix of push records.
        /// </summary>
        public const string PushIdPrefix = "psh_";

        /// <summary>
        /// Identifier prefix of audit records.
        /// </summary>
        public const string AuditIdPrefix = "aud_";

        /// <summary>
        /// Identifier prefix of captured requests.
        /// </summary>
        public const string RequestHistoryIdPrefix = "req_";

        /// <summary>
        /// Prefix of access keys.
        /// </summary>
        public const string AccessKeyPrefix = "access_";

        /// <summary>
        /// Prefix of secret keys.
        /// </summary>
        public const string SecretKeyPrefix = "secret_";

        /// <summary>
        /// Header with the access key of a signed request.
        /// </summary>
        public const string AccessKeyHeader = "x-access-key";

        /// <summary>
        /// Header with the time of a signed request, RFC 3339 UTC.
        /// </summary>
        public const string DateHeader = "x-date";

        /// <summary>
        /// Header with the nonce of a signed request.
        /// </summary>
        public const string NonceHeader = "x-nonce";

        /// <summary>
        /// Header with the signature of a signed request.
        /// </summary>
        public const string SignatureHeader = "x-signature";

        /// <summary>
        /// Header with a raw secret key. The relay refuses it.
        /// </summary>
        public const string SecretKeyHeader = "x-secret-key";

        /// <summary>
        /// Header with the publisher's admin key.
        /// </summary>
        public const string AdminKeyHeader = "x-api-key";

        /// <summary>
        /// Longest title of a notification, in characters.
        /// </summary>
        public const int MaxTitleLength = 64;

        /// <summary>
        /// Longest body of a notification, in characters.
        /// </summary>
        public const int MaxBodyLength = 178;

        /// <summary>
        /// Longest time to live of a notification, in seconds.
        /// </summary>
        public const int MaxTimeToLiveSeconds = 3600;
    }
}

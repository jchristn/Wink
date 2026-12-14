namespace Wink.Relay.Core.Observability
{
    /// <summary>
    /// Names of relay telemetry sources and instruments. Labels are low cardinality only: no server, device, or household
    /// identifiers. Those may appear on spans.
    /// </summary>
    public static class RelayTelemetryNames
    {
        /// <summary>
        /// Relay meter and activity source.
        /// </summary>
        public const string SourceName = "WinkRelay";

        /// <summary>
        /// Watson meter and activity source.
        /// </summary>
        public const string WatsonSourceName = "Watson";

        /// <summary>
        /// Outbound HTTP meter.
        /// </summary>
        public const string HttpClientMeterName = "System.Net.Http";

        /// <summary>
        /// Pushes by platform and outcome.
        /// </summary>
        public const string PushesTotal = "wink_relay.pushes.total";

        /// <summary>
        /// Duration of requests to Expo, by operation.
        /// </summary>
        public const string ProviderDuration = "wink_relay.provider.duration";

        /// <summary>
        /// Requests to Expo, by operation and outcome.
        /// </summary>
        public const string ProviderRequests = "wink_relay.provider.requests";

        /// <summary>
        /// Refusals by limit.
        /// </summary>
        public const string RateLimitedTotal = "wink_relay.rate_limited.total";

        /// <summary>
        /// Server registrations by outcome.
        /// </summary>
        public const string RegistrationsTotal = "wink_relay.registrations.total";

        /// <summary>
        /// Authentication outcomes by scheme.
        /// </summary>
        public const string AuthRequests = "wink_relay.auth.requests";

        /// <summary>
        /// Receipts read, by outcome.
        /// </summary>
        public const string ReceiptsTotal = "wink_relay.receipts.total";

        /// <summary>
        /// Active registered servers.
        /// </summary>
        public const string Servers = "wink_relay.servers";

        /// <summary>
        /// Active devices by platform.
        /// </summary>
        public const string Devices = "wink_relay.devices";

        /// <summary>
        /// Span name of a send request to Expo.
        /// </summary>
        public const string ExpoSendSpan = "expo send";

        /// <summary>
        /// Span name of a receipts request to Expo.
        /// </summary>
        public const string ExpoReceiptsSpan = "expo receipts";
    }
}

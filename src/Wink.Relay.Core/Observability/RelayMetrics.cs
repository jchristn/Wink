namespace Wink.Relay.Core.Observability
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics.Metrics;
    using System.Threading;

    /// <summary>
    /// Relay instruments. Recording is cheap when nothing is listening. Thread safety: safe for concurrent use.
    /// </summary>
    public static class RelayMetrics
    {
        #region Private-Members

        private static readonly Meter _Meter = new Meter(RelayTelemetryNames.SourceName);
        private static readonly Counter<long> _Pushes = _Meter.CreateCounter<long>(RelayTelemetryNames.PushesTotal, "{push}", "Pushes by platform and outcome.");
        private static readonly Histogram<double> _ProviderDuration = _Meter.CreateHistogram<double>(RelayTelemetryNames.ProviderDuration, "s", "Duration of requests to Expo.");
        private static readonly Counter<long> _ProviderRequests = _Meter.CreateCounter<long>(RelayTelemetryNames.ProviderRequests, "{request}", "Requests to Expo.");
        private static readonly Counter<long> _RateLimited = _Meter.CreateCounter<long>(RelayTelemetryNames.RateLimitedTotal, "{refusal}", "Refusals by limit.");
        private static readonly Counter<long> _Registrations = _Meter.CreateCounter<long>(RelayTelemetryNames.RegistrationsTotal, "{registration}", "Server registrations.");
        private static readonly Counter<long> _Auth = _Meter.CreateCounter<long>(RelayTelemetryNames.AuthRequests, "{request}", "Authentication outcomes.");
        private static readonly Counter<long> _Receipts = _Meter.CreateCounter<long>(RelayTelemetryNames.ReceiptsTotal, "{receipt}", "Receipts read.");
        private static long _ServerCount = 0;
        private static Dictionary<string, long> _DeviceCounts = new Dictionary<string, long>(StringComparer.Ordinal);

        #endregion

        #region Constructors-and-Factories

        static RelayMetrics()
        {
            _Meter.CreateObservableGauge<long>(RelayTelemetryNames.Servers, () => Interlocked.Read(ref _ServerCount), "{server}", "Active registered servers.");
            _Meter.CreateObservableGauge<long>(RelayTelemetryNames.Devices, ObserveDevices, "{device}", "Active devices by platform.");
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Record the outcome of a push.
        /// </summary>
        /// <param name="platform">Platform.</param>
        /// <param name="outcome">Outcome.</param>
        public static void RecordPush(string platform, string outcome)
        {
            _Pushes.Add(1, Tag("platform", platform), Tag("outcome", outcome));
        }

        /// <summary>
        /// Record a request to Expo.
        /// </summary>
        /// <param name="operation">"send" or "receipts".</param>
        /// <param name="outcome">Outcome, such as "success", "rate_limited", or "error".</param>
        /// <param name="seconds">Duration.</param>
        public static void RecordProvider(string operation, string outcome, double seconds)
        {
            _ProviderRequests.Add(1, Tag("operation", operation), Tag("outcome", outcome));
            _ProviderDuration.Record(seconds, Tag("operation", operation));
        }

        /// <summary>
        /// Record a refusal by a limit.
        /// </summary>
        /// <param name="limit">"server", "device", "registration", or "lockout".</param>
        public static void RecordRateLimited(string limit)
        {
            _RateLimited.Add(1, Tag("limit", limit));
        }

        /// <summary>
        /// Record a registration attempt.
        /// </summary>
        /// <param name="outcome">"success" or "rate_limited".</param>
        public static void RecordRegistration(string outcome)
        {
            _Registrations.Add(1, Tag("outcome", outcome));
        }

        /// <summary>
        /// Record an authentication outcome.
        /// </summary>
        /// <param name="scheme">"signature" or "admin".</param>
        /// <param name="outcome">"success", "failure", or "rate_limited".</param>
        public static void RecordAuth(string scheme, string outcome)
        {
            _Auth.Add(1, Tag("scheme", scheme), Tag("outcome", outcome));
        }

        /// <summary>
        /// Record a receipt.
        /// </summary>
        /// <param name="outcome">Outcome.</param>
        public static void RecordReceipt(string outcome)
        {
            _Receipts.Add(1, Tag("outcome", outcome));
        }

        /// <summary>
        /// Set the numbers behind the gauges. Called by the maintenance loop, so that a scrape never reads the database.
        /// </summary>
        /// <param name="servers">Active servers.</param>
        /// <param name="devices">Active devices by platform.</param>
        public static void SetCounts(long servers, Dictionary<string, long> devices)
        {
            Interlocked.Exchange(ref _ServerCount, servers);
            Volatile.Write(ref _DeviceCounts, new Dictionary<string, long>(devices ?? new Dictionary<string, long>(), StringComparer.Ordinal));
        }

        #endregion

        #region Private-Methods

        private static KeyValuePair<string, object?> Tag(string name, string value)
        {
            return new KeyValuePair<string, object?>(name, value);
        }

        private static IEnumerable<Measurement<long>> ObserveDevices()
        {
            Dictionary<string, long> counts = Volatile.Read(ref _DeviceCounts);
            foreach (KeyValuePair<string, long> kvp in counts)
            {
                yield return new Measurement<long>(kvp.Value, Tag("platform", kvp.Key));
            }
        }

        #endregion
    }
}

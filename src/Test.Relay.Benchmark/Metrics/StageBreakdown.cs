namespace Test.Relay.Benchmark.Metrics
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Where the relay spent its time during a phase, from the difference of its own Prometheus histograms, plus the CPU and
    /// memory it used. Relay time is the server-side request time minus the time spent waiting for the provider.
    /// </summary>
    public class StageBreakdown
    {
        #region Public-Members

        /// <summary>
        /// Notification requests the relay's HTTP server finished.
        /// </summary>
        public double ServerRequests { get; set; } = 0;

        /// <summary>
        /// Mean server-side time of a notification request, in milliseconds.
        /// </summary>
        public double ServerMeanMs { get; set; } = 0;

        /// <summary>
        /// Send calls to the provider.
        /// </summary>
        public double ProviderSends { get; set; } = 0;

        /// <summary>
        /// Mean time of a send call to the provider, in milliseconds.
        /// </summary>
        public double ProviderSendMeanMs { get; set; } = 0;

        /// <summary>
        /// Mean server-side time of a notification request without the provider wait, in milliseconds.
        /// </summary>
        public double RelayOwnMeanMs { get; set; } = 0;

        /// <summary>
        /// Receipt calls to the provider (the background receipt check).
        /// </summary>
        public double ReceiptCalls { get; set; } = 0;

        /// <summary>
        /// CPU seconds the relay process used.
        /// </summary>
        public double CpuSeconds { get; set; } = 0;

        /// <summary>
        /// CPU milliseconds per 1000 notification requests.
        /// </summary>
        public double CpuMsPer1kRequests { get; set; } = 0;

        /// <summary>
        /// Working set of the relay process at the end of the phase, in MiB, when reported.
        /// </summary>
        public double WorkingSetMiB { get; set; } = 0;

        #endregion

        #region Private-Members

        private static readonly Dictionary<string, string> _NotificationRoute = new Dictionary<string, string>(StringComparer.Ordinal) { { "http_route", "/v1.0/notifications*" } };
        private static readonly Dictionary<string, string> _Send = new Dictionary<string, string>(StringComparer.Ordinal) { { "operation", "send" } };
        private static readonly Dictionary<string, string> _Receipts = new Dictionary<string, string>(StringComparer.Ordinal) { { "operation", "receipts" } };

        #endregion

        #region Public-Methods

        /// <summary>
        /// Difference of two scrapes.
        /// </summary>
        /// <param name="before">Scrape at the start of the phase.</param>
        /// <param name="after">Scrape at the end of the phase.</param>
        /// <returns>Breakdown.</returns>
        public static StageBreakdown Between(PrometheusSnapshot before, PrometheusSnapshot after)
        {
            StageBreakdown stage = new StageBreakdown();
            double serverSum = Delta(before, after, "http_server_request_duration_seconds_sum", _NotificationRoute);
            stage.ServerRequests = Delta(before, after, "http_server_request_duration_seconds_count", _NotificationRoute);
            double sendSum = Delta(before, after, "wink_relay_provider_duration_seconds_sum", _Send);
            stage.ProviderSends = Delta(before, after, "wink_relay_provider_duration_seconds_count", _Send);
            stage.ReceiptCalls = Delta(before, after, "wink_relay_provider_duration_seconds_count", _Receipts);
            stage.ServerMeanMs = stage.ServerRequests > 0 ? LatencyStats.Round(serverSum * 1000 / stage.ServerRequests) : 0;
            stage.ProviderSendMeanMs = stage.ProviderSends > 0 ? LatencyStats.Round(sendSum * 1000 / stage.ProviderSends) : 0;
            stage.RelayOwnMeanMs = stage.ServerRequests > 0 ? LatencyStats.Round((serverSum - sendSum) * 1000 / stage.ServerRequests) : 0;
            stage.CpuSeconds = LatencyStats.Round(Delta(before, after, "dotnet_process_cpu_time_seconds_total", null));
            stage.CpuMsPer1kRequests = stage.ServerRequests > 0 ? LatencyStats.Round(stage.CpuSeconds * 1000 * 1000 / stage.ServerRequests) : 0;
            stage.WorkingSetMiB = LatencyStats.Round(after.Sum("dotnet_process_memory_working_set_bytes", null) / (1024.0 * 1024.0));
            return stage;
        }

        #endregion

        #region Private-Methods

        private static double Delta(PrometheusSnapshot before, PrometheusSnapshot after, string name, IReadOnlyDictionary<string, string>? labels)
        {
            return Math.Max(0, after.Sum(name, labels) - before.Sum(name, labels));
        }

        #endregion
    }
}

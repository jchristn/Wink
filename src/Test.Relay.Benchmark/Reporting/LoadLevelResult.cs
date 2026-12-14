namespace Test.Relay.Benchmark.Reporting
{
    using System;
    using System.Collections.Generic;
    using Test.Relay.Benchmark.Metrics;

    /// <summary>
    /// One load level: a mode at a target rate.
    /// </summary>
    public class LoadLevelResult
    {
        /// <summary>
        /// closed or open.
        /// </summary>
        public string Mode { get; set; } = String.Empty;

        /// <summary>
        /// Target requests per second.
        /// </summary>
        public int TargetRate { get; set; } = 0;

        /// <summary>
        /// Workers of a closed loop; 0 for an open loop.
        /// </summary>
        public int Workers { get; set; } = 0;

        /// <summary>
        /// Devices per request.
        /// </summary>
        public int Batch { get; set; } = 1;

        /// <summary>
        /// Seconds from the first scheduled send to the last completion.
        /// </summary>
        public double MeasuredSeconds { get; set; } = 0;

        /// <summary>
        /// Requests sent in the measured window, skipped ones included. A closed loop that falls behind sends fewer than its rate asks for.
        /// </summary>
        public int Scheduled { get; set; } = 0;

        /// <summary>
        /// Requests that got an answer or an error.
        /// </summary>
        public int Completed { get; set; } = 0;

        /// <summary>
        /// Requests answered 200 with every device Accepted.
        /// </summary>
        public int Succeeded { get; set; } = 0;

        /// <summary>
        /// Requests that did not succeed.
        /// </summary>
        public int Failed { get; set; } = 0;

        /// <summary>
        /// Open loop sends not made because the in-flight cap was reached. They count as failures.
        /// </summary>
        public int Skipped { get; set; } = 0;

        /// <summary>
        /// Failures by status or outcome.
        /// </summary>
        public Dictionary<string, int> ErrorsByKind { get; set; } = new Dictionary<string, int>(StringComparer.Ordinal);

        /// <summary>
        /// Successful requests per measured second.
        /// </summary>
        public double Throughput { get; set; } = 0;

        /// <summary>
        /// Accepted pushes per measured second.
        /// </summary>
        public double MessagesPerSecond { get; set; } = 0;

        /// <summary>
        /// Throughput over the target rate.
        /// </summary>
        public double AchievedRatio { get; set; } = 0;

        /// <summary>
        /// Failed over scheduled.
        /// </summary>
        public double ErrorRate { get; set; } = 0;

        /// <summary>
        /// Latency of successful requests. Open loop measures from the scheduled send time, closed loop from the actual one.
        /// </summary>
        public LatencyStats Latency { get; set; } = new LatencyStats();

        /// <summary>
        /// Open loop sends made more than 5 ms after their scheduled time (client lag, included in the latency).
        /// </summary>
        public int LateSends { get; set; } = 0;

        /// <summary>
        /// Server-side breakdown, when the metrics endpoint was readable.
        /// </summary>
        public StageBreakdown? Stage { get; set; } = null;

        /// <summary>
        /// Messages the stub received during the level, warmup included.
        /// </summary>
        public long ProviderMessages { get; set; } = 0;

        /// <summary>
        /// Pushes the relay reported Accepted during the level, warmup included.
        /// </summary>
        public long AcceptedMessages { get; set; } = 0;

        /// <summary>
        /// Whether every accepted push reached the stub exactly once by count.
        /// </summary>
        public bool Reconciled { get; set; } = false;

        /// <summary>
        /// Latency of every successful request, in milliseconds, in completion order.
        /// </summary>
        public List<double> Samples { get; set; } = new List<double>();
    }
}

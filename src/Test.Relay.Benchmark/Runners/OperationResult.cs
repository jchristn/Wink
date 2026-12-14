namespace Test.Relay.Benchmark.Runners
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;

    /// <summary>
    /// One request of a load or resilience loop. Times are Stopwatch timestamps.
    /// </summary>
    public class OperationResult
    {
        #region Public-Members

        /// <summary>
        /// Position in the schedule.
        /// </summary>
        public int Index { get; set; } = 0;

        /// <summary>
        /// Phase or level the request belongs to.
        /// </summary>
        public string Tag { get; set; } = String.Empty;

        /// <summary>
        /// When the request should have been sent.
        /// </summary>
        public long ScheduledTicks { get; set; } = 0;

        /// <summary>
        /// When it was sent.
        /// </summary>
        public long StartTicks { get; set; } = 0;

        /// <summary>
        /// When the answer (or the error) arrived.
        /// </summary>
        public long EndTicks { get; set; } = 0;

        /// <summary>
        /// Not sent, because the open loop's in-flight cap was reached.
        /// </summary>
        public bool Skipped { get; set; } = false;

        /// <summary>
        /// HTTP status, or 0 for no answer.
        /// </summary>
        public int StatusCode { get; set; } = 0;

        /// <summary>
        /// Answered 200 with every device Accepted.
        /// </summary>
        public bool Success { get; set; } = false;

        /// <summary>
        /// Why it did not succeed, such as "status 500", "Failed", or "transport".
        /// </summary>
        public string? ErrorKind { get; set; } = null;

        /// <summary>
        /// Accepted pushes in the answer.
        /// </summary>
        public int Accepted { get; set; } = 0;

        /// <summary>
        /// Device outcomes of a 200 answer.
        /// </summary>
        public List<string> Outcomes { get; set; } = new List<string>();

        /// <summary>
        /// Whether a non-2xx body was JSON.
        /// </summary>
        public bool BodyIsJson { get; set; } = true;

        /// <summary>
        /// Milliseconds from the scheduled send to the answer.
        /// </summary>
        public double FromScheduledMs
        {
            get
            {
                return (EndTicks - ScheduledTicks) * 1000.0 / Stopwatch.Frequency;
            }
        }

        /// <summary>
        /// Milliseconds from the actual send to the answer.
        /// </summary>
        public double FromStartMs
        {
            get
            {
                return (EndTicks - StartTicks) * 1000.0 / Stopwatch.Frequency;
            }
        }

        /// <summary>
        /// Milliseconds the send started after its scheduled time.
        /// </summary>
        public double LagMs
        {
            get
            {
                return (StartTicks - ScheduledTicks) * 1000.0 / Stopwatch.Frequency;
            }
        }

        #endregion
    }
}

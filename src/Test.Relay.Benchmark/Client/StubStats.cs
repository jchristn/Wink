namespace Test.Relay.Benchmark.Client
{
    /// <summary>
    /// Counters of the stub since it started or was last reset.
    /// </summary>
    public class StubStats
    {
        /// <summary>
        /// Send requests received.
        /// </summary>
        public long SendRequests { get; set; } = 0;

        /// <summary>
        /// Messages received in send requests that were answered with tickets.
        /// </summary>
        public long Messages { get; set; } = 0;

        /// <summary>
        /// Receipt requests received.
        /// </summary>
        public long ReceiptRequests { get; set; } = 0;

        /// <summary>
        /// Receipt identifiers asked for.
        /// </summary>
        public long ReceiptIds { get; set; } = 0;

        /// <summary>
        /// Requests refused for a wrong bearer token.
        /// </summary>
        public long Unauthorized { get; set; } = 0;

        /// <summary>
        /// Push and receipt requests answered in a mode other than Ok (slow, failing, dropped, or rate limited).
        /// </summary>
        public long FaultAnswers { get; set; } = 0;

        /// <summary>
        /// Messages not kept because the record limit was reached.
        /// </summary>
        public long RecordsDropped { get; set; } = 0;

        /// <summary>
        /// Current mode.
        /// </summary>
        public string Mode { get; set; } = "Ok";

        /// <summary>
        /// Current delay.
        /// </summary>
        public int DelayMs { get; set; } = 0;
    }
}

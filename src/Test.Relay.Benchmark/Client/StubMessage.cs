namespace Test.Relay.Benchmark.Client
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// One message as the stub received it, with the ticket it answered.
    /// </summary>
    public class StubMessage
    {
        /// <summary>
        /// Order of arrival, from 1.
        /// </summary>
        public long Sequence { get; set; } = 0;

        /// <summary>
        /// When it arrived.
        /// </summary>
        public DateTime ReceivedUtc { get; set; } = DateTime.MinValue;

        /// <summary>
        /// Authorization header of the request.
        /// </summary>
        public string? Authorization { get; set; } = null;

        /// <summary>
        /// Push token.
        /// </summary>
        public string? To { get; set; } = null;

        /// <summary>
        /// Title.
        /// </summary>
        public string? Title { get; set; } = null;

        /// <summary>
        /// Body.
        /// </summary>
        public string? Body { get; set; } = null;

        /// <summary>
        /// Data fields.
        /// </summary>
        public Dictionary<string, string> Data { get; set; } = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>
        /// Sound.
        /// </summary>
        public string? Sound { get; set; } = null;

        /// <summary>
        /// Priority.
        /// </summary>
        public string? Priority { get; set; } = null;

        /// <summary>
        /// Android channel.
        /// </summary>
        public string? ChannelId { get; set; } = null;

        /// <summary>
        /// Time to live in seconds.
        /// </summary>
        public int? Ttl { get; set; } = null;

        /// <summary>
        /// Ticket status answered: ok or error.
        /// </summary>
        public string TicketStatus { get; set; } = "ok";

        /// <summary>
        /// Ticket identifier answered, for ok tickets.
        /// </summary>
        public string? TicketId { get; set; } = null;

        /// <summary>
        /// Ticket error answered, for error tickets.
        /// </summary>
        public string? TicketError { get; set; } = null;
    }
}

namespace Wink.Relay.Core.Services
{
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Delivers pushes and reads their receipts.
    /// </summary>
    public interface IPushSender
    {
        /// <summary>
        /// Send messages in one request. Never throws for a provider failure: the result says what happened.
        /// </summary>
        /// <param name="messages">Messages, at most 100.</param>
        /// <param name="serverId">Server the messages are for, for the span.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Result.</returns>
        Task<PushSendResult> SendAsync(IReadOnlyList<PushMessage> messages, string serverId, CancellationToken token = default);

        /// <summary>
        /// Read receipts in one request. Never throws for a provider failure: the result says what happened.
        /// </summary>
        /// <param name="ticketIds">Ticket identifiers, at most 1000.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Result.</returns>
        Task<ReceiptResult> GetReceiptsAsync(IReadOnlyList<string> ticketIds, CancellationToken token = default);
    }
}

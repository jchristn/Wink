namespace Test.Shared
{
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Enums;
    using Wink.Core.Notifications;

    /// <summary>
    /// A sender for tests that keeps what it was asked to send and answers with the results it is given. It stands in for
    /// the relay sender, which is not part of this build.
    /// </summary>
    public sealed class RecordingSender : INotificationSender
    {
        /// <inheritdoc />
        public NotificationSenderTypeEnum Sender { get; }

        /// <summary>
        /// Targets it was asked to send to, one entry per attempt.
        /// </summary>
        public List<NotificationTarget> Targets
        {
            get
            {
                return _Targets.ToList();
            }
        }

        /// <summary>
        /// Messages it was asked to send, one entry per attempt.
        /// </summary>
        public List<NotificationMessage> Messages
        {
            get
            {
                return _Messages.ToList();
            }
        }

        private readonly ConcurrentQueue<NotificationTarget> _Targets = new ConcurrentQueue<NotificationTarget>();
        private readonly ConcurrentQueue<NotificationMessage> _Messages = new ConcurrentQueue<NotificationMessage>();
        private readonly ConcurrentQueue<NotificationSendResult> _Results = new ConcurrentQueue<NotificationSendResult>();

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="sender">Which sender it stands in for.</param>
        public RecordingSender(NotificationSenderTypeEnum sender)
        {
            Sender = sender;
        }

        /// <summary>
        /// Answer the next attempts with these results, then with Delivered.
        /// </summary>
        /// <param name="results">Results.</param>
        public void Answer(params NotificationSendResult[] results)
        {
            foreach (NotificationSendResult result in results) _Results.Enqueue(result);
        }

        /// <summary>
        /// Forget what was sent.
        /// </summary>
        public void Clear()
        {
            _Targets.Clear();
            _Messages.Clear();
        }

        /// <inheritdoc />
        public Task<NotificationSendResult> SendAsync(NotificationMessage message, NotificationTarget target, CancellationToken token)
        {
            _Targets.Enqueue(target);
            _Messages.Enqueue(message);
            NotificationSendResult? result;
            return Task.FromResult(_Results.TryDequeue(out result) && result != null ? result : NotificationSendResult.Delivered(200));
        }
    }
}

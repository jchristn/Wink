namespace Wink.Core.Notifications
{
    using System;
    using System.Threading.Tasks;

    /// <summary>
    /// One phone waiting in a relay batch, and the result its caller is waiting for.
    /// </summary>
    internal sealed class RelayPendingSend
    {
        #region Public-Members

        /// <summary>
        /// The phone.
        /// </summary>
        public NotificationTarget Target { get; }

        /// <summary>
        /// Completed with the phone's result.
        /// </summary>
        public TaskCompletionSource<NotificationSendResult> Completion { get; } = new TaskCompletionSource<NotificationSendResult>(TaskCreationOptions.RunContinuationsAsynchronously);

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="target">The phone.</param>
        /// <exception cref="ArgumentNullException">Thrown when target is null.</exception>
        public RelayPendingSend(NotificationTarget target)
        {
            Target = target ?? throw new ArgumentNullException(nameof(target));
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Give the caller its result. Later calls are ignored.
        /// </summary>
        /// <param name="result">Result.</param>
        public void Complete(NotificationSendResult result)
        {
            Completion.TrySetResult(result);
        }

        #endregion
    }
}

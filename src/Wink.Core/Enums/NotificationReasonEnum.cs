namespace Wink.Core.Enums
{
    /// <summary>
    /// Why an alert was skipped or failed, for apps to show in the person's language. The Error text beside it is the
    /// English technical detail.
    /// </summary>
    public enum NotificationReasonEnum
    {
        /// <summary>
        /// The phone's alerts are paused. ReasonUntilUtc is the end of the pause.
        /// </summary>
        Paused,

        /// <summary>
        /// The phone is in its quiet hours. ReasonUntilUtc is the end of the quiet hours.
        /// </summary>
        QuietHours,

        /// <summary>
        /// The relay is off in Settings, so the Wink app gets no alerts.
        /// </summary>
        RelayOff,

        /// <summary>
        /// This server is not registered with the relay.
        /// </summary>
        RelayNotRegistered,

        /// <summary>
        /// This build of Wink cannot send this kind of alert.
        /// </summary>
        SenderUnavailable,

        /// <summary>
        /// The phone's push token cannot be read. The app registers it again when it opens.
        /// </summary>
        TokenUnreadable,

        /// <summary>
        /// Apple or Google no longer accept the phone's push token. The app registers again when it opens.
        /// </summary>
        TokenExpired,

        /// <summary>
        /// The relay does not know the phone. The app registers again when it opens.
        /// </summary>
        RelayUnknownPhone,

        /// <summary>
        /// The relay could not register the phone.
        /// </summary>
        RelayRegistrationFailed,

        /// <summary>
        /// The relay refused the alert or could not send it.
        /// </summary>
        RelayRefused,

        /// <summary>
        /// The relay could not be reached.
        /// </summary>
        RelayUnreachable,

        /// <summary>
        /// The relay answered without a result for the phone.
        /// </summary>
        RelayNoAnswer,

        /// <summary>
        /// The receiver asked Wink to send less often.
        /// </summary>
        RateLimited,

        /// <summary>
        /// The receiver answered with an HTTP error. StatusCode holds the status.
        /// </summary>
        HttpStatus,

        /// <summary>
        /// No answer in time.
        /// </summary>
        Timeout,

        /// <summary>
        /// The receiver could not be reached.
        /// </summary>
        Unreachable,

        /// <summary>
        /// The ntfy channel has no topic.
        /// </summary>
        NoTopic,

        /// <summary>
        /// The alert was not sent, for example because Wink was stopping.
        /// </summary>
        NotSent,

        /// <summary>
        /// Something unexpected went wrong. Error has the detail.
        /// </summary>
        Unexpected
    }
}

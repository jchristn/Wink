namespace Wink.Core.Notifications
{
    using System;
    using Wink.Core.Enums;

    /// <summary>
    /// The result of one attempt to send an alert.
    /// </summary>
    public class NotificationSendResult
    {
        #region Public-Members

        /// <summary>
        /// What happened.
        /// </summary>
        public NotificationOutcomeEnum Outcome { get; set; } = NotificationOutcomeEnum.Delivered;

        /// <summary>
        /// HTTP status, when there was a response.
        /// </summary>
        public int? StatusCode { get; set; } = null;

        /// <summary>
        /// Why it failed, as English technical detail.
        /// </summary>
        public string? Error { get; set; } = null;

        /// <summary>
        /// Why it failed, for apps to show in the person's language. Null when it was delivered, or when the sender did
        /// not say; the service then picks one from the outcome.
        /// </summary>
        public NotificationReasonEnum? Reason { get; set; } = null;

        /// <summary>
        /// True when the failure may pass, so that another attempt is worth making.
        /// </summary>
        public bool Temporary { get; set; } = false;

        #endregion

        #region Public-Methods

        /// <summary>
        /// A delivered alert.
        /// </summary>
        /// <param name="statusCode">HTTP status.</param>
        /// <returns>Result.</returns>
        public static NotificationSendResult Delivered(int? statusCode)
        {
            return new NotificationSendResult { Outcome = NotificationOutcomeEnum.Delivered, StatusCode = statusCode };
        }

        /// <summary>
        /// A failed alert.
        /// </summary>
        /// <param name="reason">Why, for apps.</param>
        /// <param name="error">Why, as English technical detail.</param>
        /// <param name="statusCode">HTTP status, or null.</param>
        /// <param name="temporary">True when another attempt may work.</param>
        /// <returns>Result.</returns>
        public static NotificationSendResult Failed(NotificationReasonEnum reason, string error, int? statusCode, bool temporary)
        {
            return new NotificationSendResult { Outcome = NotificationOutcomeEnum.Failed, Reason = reason, Error = error, StatusCode = statusCode, Temporary = temporary };
        }

        /// <summary>
        /// Map an HTTP status to a result: 2xx delivered, 429 rate limited, 408 and 5xx temporary failures, others permanent.
        /// </summary>
        /// <param name="statusCode">HTTP status.</param>
        /// <param name="detail">Response text for the error, or null.</param>
        /// <returns>Result.</returns>
        public static NotificationSendResult FromStatus(int statusCode, string? detail)
        {
            if (statusCode >= 200 && statusCode < 300) return Delivered(statusCode);
            string error = "HTTP " + statusCode + (String.IsNullOrWhiteSpace(detail) ? String.Empty : ": " + Shorten(detail.Trim(), 300));
            if (statusCode == 429) return new NotificationSendResult { Outcome = NotificationOutcomeEnum.RateLimited, Reason = NotificationReasonEnum.RateLimited, StatusCode = statusCode, Error = error, Temporary = true };
            return Failed(NotificationReasonEnum.HttpStatus, error, statusCode, statusCode == 408 || statusCode >= 500);
        }

        #endregion

        #region Private-Methods

        private static string Shorten(string value, int max)
        {
            return value.Length <= max ? value : value.Substring(0, max);
        }

        #endregion
    }
}

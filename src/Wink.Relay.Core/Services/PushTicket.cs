namespace Wink.Relay.Core.Services
{
    /// <summary>
    /// Expo's answer for one message of a send request.
    /// </summary>
    public class PushTicket
    {
        /// <summary>
        /// "ok" or "error".
        /// </summary>
        public string Status { get; set; } = "error";

        /// <summary>
        /// Ticket identifier when the status is "ok".
        /// </summary>
        public string? Id { get; set; } = null;

        /// <summary>
        /// Expo's message when the status is "error".
        /// </summary>
        public string? Message { get; set; } = null;

        /// <summary>
        /// Expo's error code from details.error, such as "DeviceNotRegistered", "MessageRateExceeded", or "InvalidCredentials".
        /// </summary>
        public string? Error { get; set; } = null;

        /// <summary>
        /// True when the status is "ok".
        /// </summary>
        public bool IsOk
        {
            get
            {
                return Status == "ok";
            }
        }
    }
}

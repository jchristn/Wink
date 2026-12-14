namespace Wink.Relay.Core.Services
{
    /// <summary>
    /// Expo's receipt for one ticket.
    /// </summary>
    public class PushReceipt
    {
        /// <summary>
        /// "ok" or "error".
        /// </summary>
        public string Status { get; set; } = "error";

        /// <summary>
        /// Expo's message when the status is "error".
        /// </summary>
        public string? Message { get; set; } = null;

        /// <summary>
        /// Expo's error code from details.error, such as "DeviceNotRegistered".
        /// </summary>
        public string? Error { get; set; } = null;
    }
}

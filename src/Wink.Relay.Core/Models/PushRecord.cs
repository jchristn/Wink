namespace Wink.Relay.Core.Models
{
    using System;
    using Wink.Relay.Core.Enums;
    using Wink.Relay.Core.Helpers;

    /// <summary>
    /// The outcome of one push to one device. It holds no alert text, no event, and no camera, and is kept for
    /// Retention.PushRetentionDays for rate limits, abuse review, and metrics.
    /// </summary>
    public class PushRecord
    {
        #region Public-Members

        /// <summary>
        /// Identifier (prefix "psh_").
        /// </summary>
        public string Id { get; set; } = IdGenerator.Generate(Constants.PushIdPrefix);

        /// <summary>
        /// Server that sent the push.
        /// </summary>
        public string ServerId { get; set; } = String.Empty;

        /// <summary>
        /// Device the push was for.
        /// </summary>
        public string DeviceId { get; set; } = String.Empty;

        /// <summary>
        /// Platform of the device.
        /// </summary>
        public PlatformEnum Platform { get; set; } = PlatformEnum.Ios;

        /// <summary>
        /// Outcome. Accepted until the receipt is read.
        /// </summary>
        public PushOutcomeEnum Outcome { get; set; } = PushOutcomeEnum.Accepted;

        /// <summary>
        /// What Expo answered: "ok", "error", or the HTTP status when the request failed. Null when the relay refused the push itself.
        /// </summary>
        public string? ProviderStatus { get; set; } = null;

        /// <summary>
        /// Expo's error code or message, or the relay's reason.
        /// </summary>
        public string? ProviderReason { get; set; } = null;

        /// <summary>
        /// Expo's ticket identifier, used to read the receipt.
        /// </summary>
        public string? TicketId { get; set; } = null;

        /// <summary>
        /// When the receipt was read. Null until then.
        /// </summary>
        public DateTime? ReceiptCheckedUtc { get; set; } = null;

        /// <summary>
        /// Time spent on the request to Expo, in milliseconds.
        /// </summary>
        public double DurationMs { get; set; } = 0;

        /// <summary>
        /// Creation time.
        /// </summary>
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Last change.
        /// </summary>
        public DateTime LastUpdateUtc { get; set; } = DateTime.UtcNow;

        #endregion
    }
}

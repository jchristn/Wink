namespace Test.Shared
{
    using System;
    using Wink.Core.Notifications;

    /// <summary>
    /// A fake webhook receiver that checks signatures the way a receiver should.
    /// </summary>
    public sealed class FakeWebhook : FakeReceiver
    {
        /// <summary>
        /// Whether a request carries a valid signature for a secret.
        /// </summary>
        /// <param name="request">Request.</param>
        /// <param name="secret">The channel secret.</param>
        /// <returns>True when the signature matches the timestamp and body.</returns>
        public static bool Verify(FakeRequest request, string secret)
        {
            string? timestamp = request.Header(WebhookNotificationSender.TimestampHeader);
            string? signature = request.Header(WebhookNotificationSender.SignatureHeader);
            if (timestamp == null || signature == null) return false;
            return String.Equals(WebhookNotificationSender.Sign(secret, timestamp, request.Text), signature, StringComparison.Ordinal);
        }
    }
}

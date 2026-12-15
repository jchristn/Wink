namespace Wink.Core.Notifications
{
    using System;
    using System.Globalization;
    using System.Net.Http;
    using System.Security.Cryptography;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Enums;
    using Wink.Core.Serialization;

    /// <summary>
    /// Sends alerts as a JSON POST to a URL. When the channel has a secret, the request is signed: the header
    /// X-Wink-Timestamp holds the Unix time in seconds, and X-Wink-Signature holds the lowercase hexadecimal HMAC-SHA256,
    /// keyed with the secret, of the timestamp, a period, and the exact body.
    /// Thread safety: safe for concurrent use.
    /// </summary>
    public class WebhookNotificationSender : INotificationSender
    {
        #region Public-Members

        /// <summary>
        /// Header with the time the request was signed, in Unix seconds.
        /// </summary>
        public const string TimestampHeader = "X-Wink-Timestamp";

        /// <summary>
        /// Header with the signature.
        /// </summary>
        public const string SignatureHeader = "X-Wink-Signature";

        /// <inheritdoc />
        public NotificationSenderTypeEnum Sender
        {
            get
            {
                return NotificationSenderTypeEnum.Webhook;
            }
        }

        #endregion

        #region Private-Members

        private readonly HttpClient _Http;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="http">HTTP client. Not disposed by this sender.</param>
        /// <exception cref="ArgumentNullException">Thrown when http is null.</exception>
        public WebhookNotificationSender(HttpClient http)
        {
            _Http = http ?? throw new ArgumentNullException(nameof(http));
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public async Task<NotificationSendResult> SendAsync(NotificationMessage message, NotificationTarget target, CancellationToken token)
        {
            if (message == null) throw new ArgumentNullException(nameof(message));
            if (target == null) throw new ArgumentNullException(nameof(target));
            if (target.Channel == null) return NotificationSendResult.Failed(NotificationReasonEnum.SenderUnavailable, "The target is not a webhook.", null, false);

            WebhookPayload payload = new WebhookPayload
            {
                EventId = message.EventId,
                EventType = message.EventType,
                CameraId = message.CameraId,
                CameraName = message.CameraName,
                StartUtc = message.StartUtc,
                Title = AlertText.Title(target.Locale, message.EventType, message.CameraName, message.IncludeCameraNames),
                Body = AlertText.Body(target.Locale, message.EventType, message.CameraName, message.IncludeCameraNames),
                DashboardUrl = message.DashboardUrl,
                SnapshotUrl = message.SnapshotUrl
            };

            string body = WinkSerializer.Serialize(payload);
            using (HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, target.Channel.Url))
            {
                request.Content = new StringContent(body, Encoding.UTF8, Constants.JsonContentType);
                if (!String.IsNullOrEmpty(target.Secret))
                {
                    string timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
                    request.Headers.Add(TimestampHeader, timestamp);
                    request.Headers.Add(SignatureHeader, Sign(target.Secret, timestamp, body));
                }

                using (HttpResponseMessage response = await _Http.SendAsync(request, HttpCompletionOption.ResponseContentRead, token).ConfigureAwait(false))
                {
                    string detail = response.IsSuccessStatusCode ? String.Empty : await response.Content.ReadAsStringAsync(token).ConfigureAwait(false);
                    return NotificationSendResult.FromStatus((int)response.StatusCode, detail);
                }
            }
        }

        /// <summary>
        /// The signature of a webhook body, as a receiver computes it to check the request.
        /// </summary>
        /// <param name="secret">The channel secret.</param>
        /// <param name="timestamp">Value of the X-Wink-Timestamp header.</param>
        /// <param name="body">The request body, exactly as received.</param>
        /// <returns>Lowercase hexadecimal HMAC-SHA256.</returns>
        /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
        public static string Sign(string secret, string timestamp, string body)
        {
            if (String.IsNullOrEmpty(secret)) throw new ArgumentNullException(nameof(secret));
            if (timestamp == null) throw new ArgumentNullException(nameof(timestamp));
            if (body == null) throw new ArgumentNullException(nameof(body));

            byte[] mac = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(timestamp + "." + body));
            return Convert.ToHexString(mac).ToLowerInvariant();
        }

        #endregion
    }
}

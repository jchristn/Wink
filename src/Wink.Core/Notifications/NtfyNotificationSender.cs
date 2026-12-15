namespace Wink.Core.Notifications
{
    using System;
    using System.Collections.Generic;
    using System.Net.Http;
    using System.Net.Http.Headers;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Enums;
    using Wink.Core.Serialization;

    /// <summary>
    /// Sends alerts to an ntfy topic. Text alerts are published as JSON to the server's root. An alert with the event's
    /// picture is a PUT of the JPEG to the topic, with the text in the query string so that any language survives.
    /// The access token, when set, goes in an Authorization bearer header.
    /// Thread safety: safe for concurrent use.
    /// </summary>
    public class NtfyNotificationSender : INotificationSender
    {
        #region Public-Members

        /// <inheritdoc />
        public NotificationSenderTypeEnum Sender
        {
            get
            {
                return NotificationSenderTypeEnum.Ntfy;
            }
        }

        #endregion

        #region Private-Members

        private readonly HttpClient _Http;
        private readonly INotificationSnapshotSource? _Snapshots;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="http">HTTP client. Not disposed by this sender.</param>
        /// <param name="snapshots">Reads event pictures, or null to never attach them.</param>
        /// <exception cref="ArgumentNullException">Thrown when http is null.</exception>
        public NtfyNotificationSender(HttpClient http, INotificationSnapshotSource? snapshots)
        {
            _Http = http ?? throw new ArgumentNullException(nameof(http));
            _Snapshots = snapshots;
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public async Task<NotificationSendResult> SendAsync(NotificationMessage message, NotificationTarget target, CancellationToken token)
        {
            if (message == null) throw new ArgumentNullException(nameof(message));
            if (target == null) throw new ArgumentNullException(nameof(target));
            if (target.Channel == null || String.IsNullOrWhiteSpace(target.Channel.Topic)) return NotificationSendResult.Failed(NotificationReasonEnum.NoTopic, "The channel has no ntfy topic.", null, false);

            string root = target.Channel.Url.TrimEnd('/');
            string topic = target.Channel.Topic!;
            string title = AlertText.Title(target.Locale, message.EventType, message.CameraName, message.IncludeCameraNames);
            string body = AlertText.Body(target.Locale, message.EventType, message.CameraName, message.IncludeCameraNames);
            List<string> tags = new List<string>();
            if (message.EventType == NotificationEventTypeEnum.CameraOffline) tags.Add("rotating_light");

            byte[]? picture = null;
            if (target.Channel.AttachSnapshot && message.EventType == NotificationEventTypeEnum.Motion && message.EventId != null && _Snapshots != null)
            {
                picture = await _Snapshots.ReadSnapshotAsync(message.EventId, message.SnapshotWaitSeconds, token).ConfigureAwait(false);
            }

            using (HttpRequestMessage request = picture != null
                ? Attachment(root, topic, title, body, message.DashboardUrl, tags, picture)
                : Text(root, topic, title, body, message.DashboardUrl, tags))
            {
                if (!String.IsNullOrEmpty(target.Secret)) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", target.Secret);
                using (HttpResponseMessage response = await _Http.SendAsync(request, HttpCompletionOption.ResponseContentRead, token).ConfigureAwait(false))
                {
                    string detail = response.IsSuccessStatusCode ? String.Empty : await response.Content.ReadAsStringAsync(token).ConfigureAwait(false);
                    return NotificationSendResult.FromStatus((int)response.StatusCode, detail);
                }
            }
        }

        #endregion

        #region Private-Methods

        private static HttpRequestMessage Text(string root, string topic, string title, string body, string? click, List<string> tags)
        {
            Dictionary<string, object> json = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                { "topic", topic },
                { "title", title },
                { "message", body },
                { "priority", 4 }
            };
            if (!String.IsNullOrEmpty(click)) json["click"] = click;
            if (tags.Count > 0) json["tags"] = tags;

            HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, root);
            request.Content = new StringContent(WinkSerializer.Serialize(json), Encoding.UTF8, Constants.JsonContentType);
            return request;
        }

        private static HttpRequestMessage Attachment(string root, string topic, string title, string body, string? click, List<string> tags, byte[] picture)
        {
            StringBuilder url = new StringBuilder(root + "/" + Uri.EscapeDataString(topic));
            url.Append("?title=").Append(Uri.EscapeDataString(title));
            url.Append("&message=").Append(Uri.EscapeDataString(body));
            url.Append("&priority=4");
            url.Append("&filename=snapshot.jpg");
            if (!String.IsNullOrEmpty(click)) url.Append("&click=").Append(Uri.EscapeDataString(click));
            if (tags.Count > 0) url.Append("&tags=").Append(Uri.EscapeDataString(String.Join(",", tags)));

            HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Put, url.ToString());
            ByteArrayContent content = new ByteArrayContent(picture);
            content.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
            request.Content = content;
            return request;
        }

        #endregion
    }
}

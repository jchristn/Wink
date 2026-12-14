namespace Wink.Relay.Core.Services
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Globalization;
    using System.IO;
    using System.Net;
    using System.Net.Http;
    using System.Net.Http.Headers;
    using System.Text;
    using System.Text.Encodings.Web;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Wink.Relay.Core.Observability;
    using Wink.Relay.Core.Settings;

    /// <summary>
    /// Sends pushes through Expo's push service: POST {BaseUrl}/--/api/v2/push/send with the Expo access token as a bearer
    /// token, and receipts from {BaseUrl}/--/api/v2/push/getReceipts. Expo holds the publisher's Apple and Google keys.
    /// The alert text is in the request body only: it is never logged or put on a span. After Expo answers 429, every send
    /// is refused at once for the time Expo asked for (Retry-After, default one second, at most 60).
    /// Thread safety: safe for concurrent use.
    /// </summary>
    public class ExpoPushSender : IPushSender, IDisposable
    {
        #region Public-Members

        /// <summary>
        /// Path of the send endpoint.
        /// </summary>
        public const string SendPath = "/--/api/v2/push/send";

        /// <summary>
        /// Path of the receipts endpoint.
        /// </summary>
        public const string ReceiptsPath = "/--/api/v2/push/getReceipts";

        #endregion

        #region Private-Members

        private const string _Header = "[ExpoPushSender] ";

        private readonly Func<RelaySettings> _Settings;
        private readonly LoggingModule _Logging;
        private readonly HttpClient _Http;
        private long _BackoffUntilTicks = 0;
        private bool _Disposed = false;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="settings">Live settings.</param>
        /// <param name="logging">Log.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
        public ExpoPushSender(Func<RelaySettings> settings, LoggingModule logging)
        {
            _Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _Logging = logging ?? throw new ArgumentNullException(nameof(logging));
            SocketsHttpHandler handler = new SocketsHttpHandler
            {
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
                PooledConnectionLifetime = TimeSpan.FromMinutes(5)
            };

            _Http = new HttpClient(handler, true) { Timeout = Timeout.InfiniteTimeSpan };
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public async Task<PushSendResult> SendAsync(IReadOnlyList<PushMessage> messages, string serverId, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(messages);
            ExpoSettings settings = _Settings().Expo;
            PushSendResult result = new PushSendResult();
            if (messages.Count < 1)
            {
                result.Success = true;
                return result;
            }

            long backoff = Interlocked.Read(ref _BackoffUntilTicks);
            if (backoff > DateTime.UtcNow.Ticks)
            {
                result.RateLimited = true;
                result.StatusCode = 429;
                result.Error = "MessageRateExceeded";
                RelayMetrics.RecordProvider("send", "backoff", 0);
                return result;
            }

            Uri uri = new Uri(settings.BaseUrl + SendPath);
            using (Activity? activity = RelayTelemetry.Source.StartActivity(RelayTelemetryNames.ExpoSendSpan, ActivityKind.Client))
            {
                activity?.SetTag("server.address", uri.Host);
                activity?.SetTag("server.port", uri.Port);
                activity?.SetTag("wink_relay.server_id", serverId);
                activity?.SetTag("wink_relay.message_count", messages.Count);

                Stopwatch watch = Stopwatch.StartNew();
                string outcome;
                try
                {
                    using (HttpRequestMessage request = BuildRequest(uri, settings.AccessToken, SendBody(messages)))
                    using (CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(token))
                    {
                        timeout.CancelAfter(settings.TimeoutMs);
                        using (HttpResponseMessage response = await _Http.SendAsync(request, timeout.Token).ConfigureAwait(false))
                        {
                            result.StatusCode = (int)response.StatusCode;
                            string text = await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false);
                            if (response.StatusCode == HttpStatusCode.TooManyRequests)
                            {
                                result.RateLimited = true;
                                result.Error = "MessageRateExceeded";
                                StartBackoff(response);
                                outcome = "rate_limited";
                            }
                            else if (response.StatusCode != HttpStatusCode.OK)
                            {
                                result.Error = "Expo answered " + result.StatusCode + RequestError(text);
                                outcome = "error";
                            }
                            else
                            {
                                result.Tickets = ParseTickets(text);
                                result.Success = result.Tickets.Count == messages.Count;
                                if (!result.Success) result.Error = "Expo answered " + result.Tickets.Count + " tickets for " + messages.Count + " messages.";
                                outcome = result.Success ? "success" : "error";
                            }
                        }
                    }
                }
                catch (OperationCanceledException) when (!token.IsCancellationRequested)
                {
                    result.Error = "Expo did not answer within " + settings.TimeoutMs + " ms.";
                    outcome = "timeout";
                }
                catch (HttpRequestException ex)
                {
                    result.Error = "Expo could not be reached: " + ex.Message;
                    outcome = "unreachable";
                }
                catch (JsonException)
                {
                    result.Error = "Expo answered with a body that is not valid JSON.";
                    outcome = "error";
                }

                watch.Stop();
                result.DurationMs = Math.Round(watch.Elapsed.TotalMilliseconds, 3);
                RelayMetrics.RecordProvider("send", outcome, watch.Elapsed.TotalSeconds);
                activity?.SetTag("http.response.status_code", result.StatusCode);
                activity?.SetTag("wink_relay.outcome", outcome);
                if (outcome != "success") activity?.SetStatus(ActivityStatusCode.Error, result.Error);
                if (outcome != "success") _Logging.Warn(_Header + "send for server " + serverId + " failed: " + result.Error);
                return result;
            }
        }

        /// <inheritdoc />
        public async Task<ReceiptResult> GetReceiptsAsync(IReadOnlyList<string> ticketIds, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(ticketIds);
            ExpoSettings settings = _Settings().Expo;
            ReceiptResult result = new ReceiptResult();
            if (ticketIds.Count < 1)
            {
                result.Success = true;
                return result;
            }

            Uri uri = new Uri(settings.BaseUrl + ReceiptsPath);
            using (Activity? activity = RelayTelemetry.Source.StartActivity(RelayTelemetryNames.ExpoReceiptsSpan, ActivityKind.Client))
            {
                activity?.SetTag("server.address", uri.Host);
                activity?.SetTag("server.port", uri.Port);
                activity?.SetTag("wink_relay.ticket_count", ticketIds.Count);

                Stopwatch watch = Stopwatch.StartNew();
                string outcome;
                try
                {
                    using (HttpRequestMessage request = BuildRequest(uri, settings.AccessToken, ReceiptsBody(ticketIds)))
                    using (CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(token))
                    {
                        timeout.CancelAfter(settings.TimeoutMs);
                        using (HttpResponseMessage response = await _Http.SendAsync(request, timeout.Token).ConfigureAwait(false))
                        {
                            result.StatusCode = (int)response.StatusCode;
                            string text = await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false);
                            if (response.StatusCode == HttpStatusCode.OK)
                            {
                                result.Receipts = ParseReceipts(text);
                                result.Success = true;
                                outcome = "success";
                            }
                            else
                            {
                                result.Error = "Expo answered " + result.StatusCode + RequestError(text);
                                outcome = response.StatusCode == HttpStatusCode.TooManyRequests ? "rate_limited" : "error";
                            }
                        }
                    }
                }
                catch (OperationCanceledException) when (!token.IsCancellationRequested)
                {
                    result.Error = "Expo did not answer within " + settings.TimeoutMs + " ms.";
                    outcome = "timeout";
                }
                catch (HttpRequestException ex)
                {
                    result.Error = "Expo could not be reached: " + ex.Message;
                    outcome = "unreachable";
                }
                catch (JsonException)
                {
                    result.Error = "Expo answered with a body that is not valid JSON.";
                    outcome = "error";
                }

                watch.Stop();
                RelayMetrics.RecordProvider("receipts", outcome, watch.Elapsed.TotalSeconds);
                activity?.SetTag("http.response.status_code", result.StatusCode);
                activity?.SetTag("wink_relay.outcome", outcome);
                if (outcome != "success")
                {
                    activity?.SetStatus(ActivityStatusCode.Error, result.Error);
                    _Logging.Warn(_Header + "receipts failed: " + result.Error);
                }

                return result;
            }
        }

        /// <summary>
        /// Forget a backoff that Expo asked for. For tests.
        /// </summary>
        public void ResetBackoff()
        {
            Interlocked.Exchange(ref _BackoffUntilTicks, 0);
        }

        /// <summary>
        /// Release resources.
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        #endregion

        #region Protected-Methods

        /// <summary>
        /// Release resources.
        /// </summary>
        /// <param name="disposing">True when called from Dispose.</param>
        protected virtual void Dispose(bool disposing)
        {
            if (_Disposed) return;
            if (disposing) _Http.Dispose();
            _Disposed = true;
        }

        #endregion

        #region Private-Methods

        private static HttpRequestMessage BuildRequest(Uri uri, string? accessToken, byte[] body)
        {
            HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, uri);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("gzip"));
            request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("deflate"));
            if (!String.IsNullOrWhiteSpace(accessToken)) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken.Trim());
            request.Content = new ByteArrayContent(body);
            request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json") { CharSet = "utf-8" };
            return request;
        }

        private static byte[] SendBody(IReadOnlyList<PushMessage> messages)
        {
            using (MemoryStream stream = new MemoryStream())
            {
                // Alert text goes to Expo as plain UTF-8 rather than \u escapes; the body is JSON, never HTML.
                using (Utf8JsonWriter writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
                {
                    writer.WriteStartArray();
                    foreach (PushMessage message in messages)
                    {
                        writer.WriteStartObject();
                        writer.WriteString("to", message.To);
                        writer.WriteString("title", message.Title);
                        if (!String.IsNullOrEmpty(message.Body)) writer.WriteString("body", message.Body);
                        writer.WriteStartObject("data");
                        foreach (KeyValuePair<string, string?> kvp in message.Data)
                        {
                            if (kvp.Value != null) writer.WriteString(kvp.Key, kvp.Value);
                        }

                        writer.WriteEndObject();
                        writer.WriteString("sound", "default");
                        writer.WriteString("priority", "high");
                        writer.WriteString("channelId", message.ChannelId);
                        writer.WriteNumber("ttl", message.TimeToLiveSeconds);
                        writer.WriteEndObject();
                    }

                    writer.WriteEndArray();
                }

                return stream.ToArray();
            }
        }

        private static byte[] ReceiptsBody(IReadOnlyList<string> ticketIds)
        {
            using (MemoryStream stream = new MemoryStream())
            {
                using (Utf8JsonWriter writer = new Utf8JsonWriter(stream))
                {
                    writer.WriteStartObject();
                    writer.WriteStartArray("ids");
                    foreach (string id in ticketIds) writer.WriteStringValue(id);
                    writer.WriteEndArray();
                    writer.WriteEndObject();
                }

                return stream.ToArray();
            }
        }

        private static List<PushTicket> ParseTickets(string text)
        {
            List<PushTicket> tickets = new List<PushTicket>();
            using (JsonDocument document = JsonDocument.Parse(text))
            {
                JsonElement data;
                if (document.RootElement.ValueKind != JsonValueKind.Object || !document.RootElement.TryGetProperty("data", out data)) return tickets;
                if (data.ValueKind == JsonValueKind.Object)
                {
                    tickets.Add(ReadTicket(data));
                    return tickets;
                }

                if (data.ValueKind != JsonValueKind.Array) return tickets;
                foreach (JsonElement element in data.EnumerateArray()) tickets.Add(ReadTicket(element));
            }

            return tickets;
        }

        private static PushTicket ReadTicket(JsonElement element)
        {
            PushTicket ticket = new PushTicket
            {
                Status = Text(element, "status") ?? "error",
                Id = Text(element, "id"),
                Message = Text(element, "message")
            };

            JsonElement details;
            if (element.ValueKind == JsonValueKind.Object && element.TryGetProperty("details", out details)) ticket.Error = Text(details, "error");
            return ticket;
        }

        private static Dictionary<string, PushReceipt> ParseReceipts(string text)
        {
            Dictionary<string, PushReceipt> receipts = new Dictionary<string, PushReceipt>(StringComparer.Ordinal);
            using (JsonDocument document = JsonDocument.Parse(text))
            {
                JsonElement data;
                if (document.RootElement.ValueKind != JsonValueKind.Object || !document.RootElement.TryGetProperty("data", out data) || data.ValueKind != JsonValueKind.Object) return receipts;
                foreach (JsonProperty property in data.EnumerateObject())
                {
                    PushReceipt receipt = new PushReceipt { Status = Text(property.Value, "status") ?? "error", Message = Text(property.Value, "message") };
                    JsonElement details;
                    if (property.Value.ValueKind == JsonValueKind.Object && property.Value.TryGetProperty("details", out details)) receipt.Error = Text(details, "error");
                    receipts[property.Name] = receipt;
                }
            }

            return receipts;
        }

        private static string RequestError(string text)
        {
            // Expo's whole-request errors carry a code such as "PUSH_TOO_MANY_EXPERIENCE_IDS" or "UNAUTHORIZED". Only the code is kept.
            try
            {
                using (JsonDocument document = JsonDocument.Parse(text))
                {
                    JsonElement errors;
                    if (document.RootElement.ValueKind == JsonValueKind.Object && document.RootElement.TryGetProperty("errors", out errors)
                        && errors.ValueKind == JsonValueKind.Array && errors.GetArrayLength() > 0)
                    {
                        string? code = Text(errors[0], "code");
                        if (!String.IsNullOrEmpty(code)) return ": " + code;
                    }
                }
            }
            catch (JsonException)
            {
            }

            return ".";
        }

        private static string? Text(JsonElement element, string name)
        {
            JsonElement value;
            if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out value)) return null;
            return value.ValueKind == JsonValueKind.String ? value.GetString() : value.ValueKind == JsonValueKind.Null ? null : value.GetRawText();
        }

        private void StartBackoff(HttpResponseMessage response)
        {
            double seconds = 1;
            RetryConditionHeaderValue? retry = response.Headers.RetryAfter;
            if (retry?.Delta != null) seconds = retry.Delta.Value.TotalSeconds;
            else if (retry?.Date != null) seconds = (retry.Date.Value - DateTimeOffset.UtcNow).TotalSeconds;
            seconds = Math.Clamp(seconds, 1, 60);
            Interlocked.Exchange(ref _BackoffUntilTicks, DateTime.UtcNow.AddSeconds(seconds).Ticks);
            _Logging.Warn(_Header + "Expo asked to slow down; backing off for " + seconds.ToString("0", CultureInfo.InvariantCulture) + " s");
        }

        #endregion
    }
}

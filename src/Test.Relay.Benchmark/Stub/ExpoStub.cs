namespace Test.Relay.Benchmark.Stub
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Relay.Benchmark.Client;

    /// <summary>
    /// A deterministic stand-in for Expo's push service, speaking the same protocol: POST /--/api/v2/push/send and
    /// POST /--/api/v2/push/getReceipts, with a bearer token check. What it answers depends only on the push token, the same
    /// convention as src/Test.Shared/FakeExpoPush.cs: a token containing "Gone" gets the ticket error DeviceNotRegistered,
    /// "Rate" gets MessageRateExceeded, "Creds" gets InvalidCredentials, and "Late" gets an ok ticket whose receipt says
    /// DeviceNotRegistered. Every other token gets an ok ticket and an ok receipt. Ticket IDs count up from 1, so the
    /// answers carry no randomness. Control routes under /stub set the mode (slow, error, down, rate limited) and expose what
    /// arrived, so the harness can check that the right device got the right payload.
    /// Thread safety: safe for concurrent use.
    /// </summary>
    public sealed class ExpoStub : IDisposable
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

        /// <summary>
        /// Most messages with an event ID kept for inspection. Past it, messages are still answered and counted, but not kept.
        /// </summary>
        public const int MaxRecords = 500000;

        #endregion

        #region Private-Members

        private readonly HttpListener _Listener = new HttpListener();
        private readonly string? _AccessToken;
        private readonly object _Lock = new object();
        private readonly Dictionary<string, List<StubMessage>> _ByEvent = new Dictionary<string, List<StubMessage>>(StringComparer.Ordinal);
        private readonly ConcurrentDictionary<string, string> _TicketTokens = new ConcurrentDictionary<string, string>(StringComparer.Ordinal);
        private long _Records = 0;
        private long _Sequence = 0;
        private long _TicketCounter = 0;
        private long _SendRequests = 0;
        private long _Messages = 0;
        private long _ReceiptRequests = 0;
        private long _ReceiptIds = 0;
        private long _Unauthorized = 0;
        private long _FaultAnswers = 0;
        private long _Dropped = 0;
        private StubModeBody _Mode = new StubModeBody();
        private bool _Disposed = false;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="prefix">Listener prefix, such as http://127.0.0.1:39901/ or http://+:8080/.</param>
        /// <param name="accessToken">Bearer token to require, or null to accept any.</param>
        /// <exception cref="ArgumentNullException">Thrown when prefix is null or empty.</exception>
        public ExpoStub(string prefix, string? accessToken)
        {
            if (String.IsNullOrWhiteSpace(prefix)) throw new ArgumentNullException(nameof(prefix));
            _AccessToken = String.IsNullOrWhiteSpace(accessToken) ? null : accessToken;
            _Listener.Prefixes.Add(prefix.EndsWith('/') ? prefix : prefix + "/");
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Serve until cancelled.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task RunAsync(CancellationToken token)
        {
            _Listener.Start();
            using (token.Register(() => _Listener.Stop()))
            {
                while (!token.IsCancellationRequested)
                {
                    HttpListenerContext context;
                    try
                    {
                        context = await _Listener.GetContextAsync().ConfigureAwait(false);
                    }
                    catch (HttpListenerException) when (token.IsCancellationRequested)
                    {
                        break;
                    }
                    catch (ObjectDisposedException)
                    {
                        break;
                    }

                    _ = Task.Run(() => HandleAsync(context, token), CancellationToken.None);
                }
            }
        }

        /// <summary>
        /// Stop listening.
        /// </summary>
        public void Dispose()
        {
            if (_Disposed) return;
            _Disposed = true;
            _Listener.Close();
        }

        #endregion

        #region Private-Methods

        private async Task HandleAsync(HttpListenerContext context, CancellationToken token)
        {
            try
            {
                string path = context.Request.Url?.AbsolutePath ?? "/";
                string method = context.Request.HttpMethod;
                if (method == "POST" && path == SendPath) await PushAsync(context, true, token).ConfigureAwait(false);
                else if (method == "POST" && path == ReceiptsPath) await PushAsync(context, false, token).ConfigureAwait(false);
                else if (method == "GET" && path == "/stub/health") await WriteAsync(context, 200, "{\"Status\":\"Healthy\"}", token).ConfigureAwait(false);
                else if (method == "GET" && path == "/stub/mode") await WriteAsync(context, 200, JsonSerializer.Serialize(Volatile.Read(ref _Mode), BenchmarkJson.Compact), token).ConfigureAwait(false);
                else if (method == "POST" && path == "/stub/mode") await SetModeAsync(context, token).ConfigureAwait(false);
                else if (method == "GET" && path == "/stub/stats") await WriteAsync(context, 200, JsonSerializer.Serialize(Stats(), BenchmarkJson.Compact), token).ConfigureAwait(false);
                else if (method == "GET" && path == "/stub/messages") await WriteAsync(context, 200, JsonSerializer.Serialize(Messages(context.Request.QueryString["eventId"]), BenchmarkJson.Compact), token).ConfigureAwait(false);
                else if (method == "POST" && path == "/stub/reset")
                {
                    Reset();
                    await WriteAsync(context, 200, "{}", token).ConfigureAwait(false);
                }
                else await WriteAsync(context, 404, "{\"errors\":[{\"code\":\"NOT_FOUND\",\"message\":\"No such route.\"}]}", token).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is HttpListenerException || ex is IOException || ex is ObjectDisposedException || ex is OperationCanceledException)
            {
                // The caller went away or the stub is stopping.
            }
        }

        private async Task PushAsync(HttpListenerContext context, bool send, CancellationToken token)
        {
            StubModeBody mode = Volatile.Read(ref _Mode);
            string body;
            using (StreamReader reader = new StreamReader(context.Request.InputStream, Encoding.UTF8))
            {
                body = await reader.ReadToEndAsync(token).ConfigureAwait(false);
            }

            string? authorization = context.Request.Headers["Authorization"];
            if (_AccessToken != null && authorization != "Bearer " + _AccessToken)
            {
                Interlocked.Increment(ref _Unauthorized);
                await WriteAsync(context, 401, "{\"errors\":[{\"code\":\"UNAUTHORIZED\",\"message\":\"The bearer token is not valid.\"}]}", token).ConfigureAwait(false);
                return;
            }

            StubModeEnum kind = Enum.Parse<StubModeEnum>(mode.Mode, true);
            if (kind != StubModeEnum.Ok) Interlocked.Increment(ref _FaultAnswers);
            if (kind == StubModeEnum.Down)
            {
                // Drop the connection without an answer.
                context.Response.Abort();
                return;
            }

            if (mode.DelayMs > 0) await Task.Delay(mode.DelayMs, token).ConfigureAwait(false);

            if (kind == StubModeEnum.Error)
            {
                await WriteAsync(context, 500, "{\"errors\":[{\"code\":\"INTERNAL_SERVER_ERROR\",\"message\":\"Stubbed provider error.\"}]}", token).ConfigureAwait(false);
                return;
            }

            if (kind == StubModeEnum.RateLimit)
            {
                context.Response.Headers["Retry-After"] = mode.RetryAfterSeconds.ToString(CultureInfo.InvariantCulture);
                await WriteAsync(context, 429, "{\"errors\":[{\"code\":\"TOO_MANY_REQUESTS\",\"message\":\"Stubbed rate limit.\"}]}", token).ConfigureAwait(false);
                return;
            }

            if (send)
            {
                Interlocked.Increment(ref _SendRequests);
                await WriteAsync(context, 200, Tickets(body, authorization), token).ConfigureAwait(false);
            }
            else
            {
                Interlocked.Increment(ref _ReceiptRequests);
                await WriteAsync(context, 200, Receipts(body), token).ConfigureAwait(false);
            }
        }

        private string Tickets(string body, string? authorization)
        {
            StringBuilder answer = new StringBuilder("{\"data\":[");
            using (JsonDocument document = JsonDocument.Parse(body))
            {
                List<JsonElement> messages = new List<JsonElement>();
                if (document.RootElement.ValueKind == JsonValueKind.Array) messages.AddRange(document.RootElement.EnumerateArray());
                else messages.Add(document.RootElement);

                bool first = true;
                foreach (JsonElement element in messages)
                {
                    StubMessage message = Read(element, authorization);
                    string to = message.To ?? String.Empty;
                    if (to.Contains("Gone", StringComparison.Ordinal)) Error(message, "DeviceNotRegistered");
                    else if (to.Contains("Rate", StringComparison.Ordinal)) Error(message, "MessageRateExceeded");
                    else if (to.Contains("Creds", StringComparison.Ordinal)) Error(message, "InvalidCredentials");
                    else
                    {
                        message.TicketStatus = "ok";
                        message.TicketId = "stub-ticket-" + Interlocked.Increment(ref _TicketCounter).ToString("D10", CultureInfo.InvariantCulture);
                        _TicketTokens[message.TicketId] = to;
                    }

                    Keep(message);
                    if (!first) answer.Append(',');
                    first = false;
                    if (message.TicketStatus == "ok") answer.Append("{\"status\":\"ok\",\"id\":\"").Append(message.TicketId).Append("\"}");
                    else answer.Append("{\"status\":\"error\",\"message\":\"Stubbed ").Append(message.TicketError).Append(".\",\"details\":{\"error\":\"").Append(message.TicketError).Append("\"}}");
                }
            }

            answer.Append("]}");
            return answer.ToString();
        }

        private string Receipts(string body)
        {
            StringBuilder answer = new StringBuilder("{\"data\":{");
            using (JsonDocument document = JsonDocument.Parse(body))
            {
                JsonElement ids;
                bool first = true;
                if (document.RootElement.ValueKind == JsonValueKind.Object && document.RootElement.TryGetProperty("ids", out ids) && ids.ValueKind == JsonValueKind.Array)
                {
                    foreach (JsonElement id in ids.EnumerateArray())
                    {
                        string ticket = id.GetString() ?? String.Empty;
                        Interlocked.Increment(ref _ReceiptIds);
                        string? to;
                        // A ticket the stub never issued is one Expo no longer has: it is left out of the answer.
                        if (!_TicketTokens.TryGetValue(ticket, out to)) continue;
                        if (!first) answer.Append(',');
                        first = false;
                        answer.Append(JsonSerializer.Serialize(ticket)).Append(':');
                        if (to.Contains("Late", StringComparison.Ordinal)) answer.Append("{\"status\":\"error\",\"message\":\"Stubbed DeviceNotRegistered.\",\"details\":{\"error\":\"DeviceNotRegistered\"}}");
                        else answer.Append("{\"status\":\"ok\"}");
                    }
                }
            }

            answer.Append("}}");
            return answer.ToString();
        }

        private static StubMessage Read(JsonElement element, string? authorization)
        {
            StubMessage message = new StubMessage { ReceivedUtc = DateTime.UtcNow, Authorization = authorization };
            if (element.ValueKind != JsonValueKind.Object) return message;
            message.To = Text(element, "to");
            message.Title = Text(element, "title");
            message.Body = Text(element, "body");
            message.Sound = Text(element, "sound");
            message.Priority = Text(element, "priority");
            message.ChannelId = Text(element, "channelId");
            JsonElement ttl;
            if (element.TryGetProperty("ttl", out ttl) && ttl.ValueKind == JsonValueKind.Number) message.Ttl = ttl.GetInt32();
            JsonElement data;
            if (element.TryGetProperty("data", out data) && data.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty property in data.EnumerateObject())
                {
                    message.Data[property.Name] = property.Value.ValueKind == JsonValueKind.String ? property.Value.GetString() ?? String.Empty : property.Value.GetRawText();
                }
            }

            return message;
        }

        private static void Error(StubMessage message, string error)
        {
            message.TicketStatus = "error";
            message.TicketError = error;
        }

        private void Keep(StubMessage message)
        {
            Interlocked.Increment(ref _Messages);
            message.Sequence = Interlocked.Increment(ref _Sequence);

            // Load runs send no event ID: those messages are counted, not kept.
            string? eventId;
            if (!message.Data.TryGetValue("EventId", out eventId) || String.IsNullOrEmpty(eventId)) return;
            if (Interlocked.Increment(ref _Records) > MaxRecords)
            {
                Interlocked.Increment(ref _Dropped);
                return;
            }

            lock (_Lock)
            {
                List<StubMessage>? list;
                if (!_ByEvent.TryGetValue(eventId, out list))
                {
                    list = new List<StubMessage>();
                    _ByEvent[eventId] = list;
                }

                list.Add(message);
            }
        }

        private List<StubMessage> Messages(string? eventId)
        {
            lock (_Lock)
            {
                List<StubMessage>? list;
                if (eventId == null || !_ByEvent.TryGetValue(eventId, out list)) return new List<StubMessage>();
                return list.OrderBy(m => m.Sequence).ToList();
            }
        }

        private StubStats Stats()
        {
            StubModeBody mode = Volatile.Read(ref _Mode);
            return new StubStats
            {
                SendRequests = Interlocked.Read(ref _SendRequests),
                Messages = Interlocked.Read(ref _Messages),
                ReceiptRequests = Interlocked.Read(ref _ReceiptRequests),
                ReceiptIds = Interlocked.Read(ref _ReceiptIds),
                Unauthorized = Interlocked.Read(ref _Unauthorized),
                FaultAnswers = Interlocked.Read(ref _FaultAnswers),
                RecordsDropped = Interlocked.Read(ref _Dropped),
                Mode = mode.Mode,
                DelayMs = mode.DelayMs
            };
        }

        private async Task SetModeAsync(HttpListenerContext context, CancellationToken token)
        {
            StubModeBody? mode;
            try
            {
                mode = await JsonSerializer.DeserializeAsync<StubModeBody>(context.Request.InputStream, BenchmarkJson.Compact, token).ConfigureAwait(false);
            }
            catch (JsonException)
            {
                mode = null;
            }

            StubModeEnum parsed;
            if (mode == null || !Enum.TryParse<StubModeEnum>(mode.Mode, true, out parsed) || mode.DelayMs < 0 || mode.DelayMs > 120000 || mode.RetryAfterSeconds < 0 || mode.RetryAfterSeconds > 3600)
            {
                await WriteAsync(context, 400, "{\"Error\":\"Mode must be Ok, Slow, Error, Down, or RateLimit, with DelayMs 0 to 120000 and RetryAfterSeconds 0 to 3600.\"}", token).ConfigureAwait(false);
                return;
            }

            mode.Mode = parsed.ToString();
            Volatile.Write(ref _Mode, mode);
            await WriteAsync(context, 200, JsonSerializer.Serialize(mode, BenchmarkJson.Compact), token).ConfigureAwait(false);
        }

        private void Reset()
        {
            lock (_Lock)
            {
                _ByEvent.Clear();
            }

            _TicketTokens.Clear();
            Interlocked.Exchange(ref _Records, 0);
            Interlocked.Exchange(ref _SendRequests, 0);
            Interlocked.Exchange(ref _Messages, 0);
            Interlocked.Exchange(ref _ReceiptRequests, 0);
            Interlocked.Exchange(ref _ReceiptIds, 0);
            Interlocked.Exchange(ref _Unauthorized, 0);
            Interlocked.Exchange(ref _FaultAnswers, 0);
            Interlocked.Exchange(ref _Dropped, 0);
            Volatile.Write(ref _Mode, new StubModeBody());
        }

        private static string? Text(JsonElement element, string name)
        {
            JsonElement value;
            if (!element.TryGetProperty(name, out value)) return null;
            return value.ValueKind == JsonValueKind.String ? value.GetString() : value.ValueKind == JsonValueKind.Null ? null : value.GetRawText();
        }

        private static async Task WriteAsync(HttpListenerContext context, int status, string json, CancellationToken token)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            context.Response.StatusCode = status;
            context.Response.ContentType = "application/json; charset=utf-8";
            context.Response.ContentLength64 = bytes.Length;
            await context.Response.OutputStream.WriteAsync(bytes, token).ConfigureAwait(false);
            context.Response.Close();
        }

        #endregion
    }
}

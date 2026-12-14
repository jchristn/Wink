namespace Test.Shared
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.IO;
    using System.Net;
    using System.Net.Sockets;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// A stand-in for Expo's push service: POST /--/api/v2/push/send and POST /--/api/v2/push/getReceipts, with a bearer
    /// token check. What it answers depends on the push token: a token containing "Gone" gets the ticket error
    /// DeviceNotRegistered, "Rate" gets MessageRateExceeded, "Creds" gets InvalidCredentials, and "Late" gets an ok ticket
    /// whose receipt says DeviceNotRegistered. Every other token gets an ok ticket and an ok receipt. A whole request can be
    /// made to fail with <see cref="NextStatus"/>. It depends only on the base class library, so the SDK test harness can
    /// link it too.
    /// </summary>
    public sealed class FakeExpoPush : IDisposable
    {
        #region Public-Members

        /// <summary>
        /// Base URL, such as http://127.0.0.1:12345.
        /// </summary>
        public string BaseUrl { get; }

        /// <summary>
        /// Bearer token it accepts.
        /// </summary>
        public string AccessToken { get; }

        /// <summary>
        /// When set, the next send or receipts request answers this status (429 or 500) once, with no tickets.
        /// </summary>
        public int? NextStatus { get; set; } = null;

        /// <summary>
        /// Seconds sent in Retry-After with a 429 from <see cref="NextStatus"/>.
        /// </summary>
        public int RetryAfterSeconds { get; set; } = 1;

        /// <summary>
        /// Ticket identifiers that getReceipts treats as unknown, as when Expo no longer has the receipt.
        /// </summary>
        public ConcurrentDictionary<string, bool> MissingReceipts { get; } = new ConcurrentDictionary<string, bool>(StringComparer.Ordinal);

        /// <summary>
        /// Messages received, newest last. Each is the raw JSON of one message.
        /// </summary>
        public ConcurrentQueue<string> Messages { get; } = new ConcurrentQueue<string>();

        /// <summary>
        /// Send requests received.
        /// </summary>
        public int SendRequests
        {
            get
            {
                return Volatile.Read(ref _SendRequests);
            }
        }

        /// <summary>
        /// Receipt requests received.
        /// </summary>
        public int ReceiptRequests
        {
            get
            {
                return Volatile.Read(ref _ReceiptRequests);
            }
        }

        /// <summary>
        /// Requests refused for a wrong bearer token.
        /// </summary>
        public int Unauthorized
        {
            get
            {
                return Volatile.Read(ref _Unauthorized);
            }
        }

        #endregion

        #region Private-Members

        private readonly HttpListener _Listener = new HttpListener();
        private readonly ConcurrentDictionary<string, string> _Tickets = new ConcurrentDictionary<string, string>(StringComparer.Ordinal);
        private volatile bool _Stopped = false;
        private int _SendRequests = 0;
        private int _ReceiptRequests = 0;
        private int _Unauthorized = 0;
        private long _NextTicket = 0;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Start on a free port of 127.0.0.1.
        /// </summary>
        /// <param name="accessToken">Bearer token it accepts.</param>
        public FakeExpoPush(string accessToken)
        {
            AccessToken = accessToken;
            BaseUrl = "http://127.0.0.1:" + FreePort();
            _Listener.Prefixes.Add(BaseUrl + "/");
            _Listener.Start();
            _ = Task.Run(AcceptAsync);
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// A free TCP port on 127.0.0.1.
        /// </summary>
        /// <returns>Port.</returns>
        public static int FreePort()
        {
            TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            return port;
        }

        /// <summary>
        /// Stop.
        /// </summary>
        public void Dispose()
        {
            if (_Stopped) return;
            _Stopped = true;
            _Listener.Close();
        }

        #endregion

        #region Private-Methods

        private async Task AcceptAsync()
        {
            while (!_Stopped)
            {
                try
                {
                    HttpListenerContext context = await _Listener.GetContextAsync().ConfigureAwait(false);
                    _ = Task.Run(() => ServeAsync(context));
                }
                catch (Exception) when (_Stopped)
                {
                    return;
                }
                catch (HttpListenerException)
                {
                }
            }
        }

        private async Task ServeAsync(HttpListenerContext context)
        {
            try
            {
                string path = context.Request.Url!.AbsolutePath;
                string body;
                using (StreamReader reader = new StreamReader(context.Request.InputStream, Encoding.UTF8))
                {
                    body = await reader.ReadToEndAsync().ConfigureAwait(false);
                }

                if (context.Request.Headers["Authorization"] != "Bearer " + AccessToken)
                {
                    Interlocked.Increment(ref _Unauthorized);
                    await WriteAsync(context, 401, "{\"errors\":[{\"code\":\"UNAUTHORIZED\",\"message\":\"bad token\"}]}").ConfigureAwait(false);
                    return;
                }

                bool send = path == "/--/api/v2/push/send";
                bool receipts = path == "/--/api/v2/push/getReceipts";
                if (!send && !receipts)
                {
                    await WriteAsync(context, 404, "{\"errors\":[{\"code\":\"NOT_FOUND\",\"message\":\"no route\"}]}").ConfigureAwait(false);
                    return;
                }

                if (send) Interlocked.Increment(ref _SendRequests);
                else Interlocked.Increment(ref _ReceiptRequests);

                int? status = NextStatus;
                if (status != null)
                {
                    NextStatus = null;
                    if (status.Value == 429) context.Response.Headers["Retry-After"] = RetryAfterSeconds.ToString();
                    await WriteAsync(context, status.Value, "{\"errors\":[{\"code\":\"FAKE_" + status.Value + "\",\"message\":\"fake failure\"}]}").ConfigureAwait(false);
                    return;
                }

                await WriteAsync(context, 200, send ? Tickets(body) : Receipts(body)).ConfigureAwait(false);
            }
            catch (Exception)
            {
                try
                {
                    context.Response.Abort();
                }
                catch (Exception)
                {
                }
            }
        }

        private string Tickets(string body)
        {
            StringBuilder sb = new StringBuilder("{\"data\":[");
            using (JsonDocument document = JsonDocument.Parse(body))
            {
                bool first = true;
                foreach (JsonElement message in document.RootElement.EnumerateArray())
                {
                    Messages.Enqueue(message.GetRawText());
                    string to = message.GetProperty("to").GetString() ?? String.Empty;
                    if (!first) sb.Append(',');
                    first = false;
                    if (to.Contains("Gone", StringComparison.Ordinal)) sb.Append(Error("DeviceNotRegistered"));
                    else if (to.Contains("Rate", StringComparison.Ordinal)) sb.Append(Error("MessageRateExceeded"));
                    else if (to.Contains("Creds", StringComparison.Ordinal)) sb.Append(Error("InvalidCredentials"));
                    else
                    {
                        string id = "tkt-" + Interlocked.Increment(ref _NextTicket);
                        _Tickets[id] = to.Contains("Late", StringComparison.Ordinal) ? "gone" : "ok";
                        sb.Append("{\"status\":\"ok\",\"id\":\"" + id + "\"}");
                    }
                }
            }

            return sb.Append("]}").ToString();
        }

        private string Receipts(string body)
        {
            StringBuilder sb = new StringBuilder("{\"data\":{");
            using (JsonDocument document = JsonDocument.Parse(body))
            {
                bool first = true;
                foreach (JsonElement idElement in document.RootElement.GetProperty("ids").EnumerateArray())
                {
                    string id = idElement.GetString() ?? String.Empty;
                    string? kind;
                    if (MissingReceipts.ContainsKey(id) || !_Tickets.TryGetValue(id, out kind)) continue;
                    if (!first) sb.Append(',');
                    first = false;
                    sb.Append('"').Append(id).Append("\":");
                    sb.Append(kind == "ok" ? "{\"status\":\"ok\"}" : Error("DeviceNotRegistered"));
                }
            }

            return sb.Append("}}").ToString();
        }

        private static string Error(string code)
        {
            return "{\"status\":\"error\",\"message\":\"fake " + code + "\",\"details\":{\"error\":\"" + code + "\"}}";
        }

        private static async Task WriteAsync(HttpListenerContext context, int status, string json)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            context.Response.StatusCode = status;
            context.Response.ContentType = "application/json";
            context.Response.ContentLength64 = bytes.Length;
            await context.Response.OutputStream.WriteAsync(bytes, 0, bytes.Length).ConfigureAwait(false);
            context.Response.Close();
        }

        #endregion
    }
}

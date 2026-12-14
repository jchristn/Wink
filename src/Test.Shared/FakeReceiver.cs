namespace Test.Shared
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// A small HTTP server on 127.0.0.1 that keeps every request and answers with the statuses it is told to.
    /// The base of the fake ntfy server and the fake webhook receiver.
    /// </summary>
    public class FakeReceiver : IDisposable
    {
        /// <summary>
        /// Base URL, such as http://127.0.0.1:1234.
        /// </summary>
        public string BaseUrl { get; }

        /// <summary>
        /// Requests, in the order they came.
        /// </summary>
        public List<FakeRequest> Requests
        {
            get
            {
                lock (_Requests)
                {
                    return _Requests.ToList();
                }
            }
        }

        /// <summary>
        /// Milliseconds to wait before answering, to test timeouts.
        /// </summary>
        public int DelayMs { get; set; } = 0;

        private readonly HttpListener _Listener = new HttpListener();
        private readonly List<FakeRequest> _Requests = new List<FakeRequest>();
        private readonly ConcurrentQueue<int> _Statuses = new ConcurrentQueue<int>();
        private volatile bool _Stopped = false;

        /// <summary>
        /// Start the server.
        /// </summary>
        public FakeReceiver()
        {
            BaseUrl = "http://127.0.0.1:" + ServerFixture.FreePort();
            _Listener.Prefixes.Add(BaseUrl + "/");
            _Listener.Start();
            _ = Task.Run(AcceptAsync);
        }

        /// <summary>
        /// Answer the next requests with these statuses, then with 200 again.
        /// </summary>
        /// <param name="statuses">Statuses.</param>
        public void Answer(params int[] statuses)
        {
            foreach (int status in statuses) _Statuses.Enqueue(status);
        }

        /// <summary>
        /// Forget the requests so far.
        /// </summary>
        public void Clear()
        {
            lock (_Requests)
            {
                _Requests.Clear();
            }
        }

        /// <summary>
        /// Wait until at least a number of requests have arrived.
        /// </summary>
        /// <param name="count">Requests.</param>
        /// <param name="timeoutMs">Most milliseconds to wait.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>True when they arrived.</returns>
        public async Task<bool> WaitForAsync(int count, int timeoutMs, CancellationToken token)
        {
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (DateTime.UtcNow < deadline)
            {
                if (Requests.Count >= count) return true;
                await Task.Delay(20, token).ConfigureAwait(false);
            }

            return Requests.Count >= count;
        }

        /// <summary>
        /// Stop the server.
        /// </summary>
        public void Dispose()
        {
            if (_Stopped) return;
            _Stopped = true;
            _Listener.Close();
        }

        /// <summary>
        /// The status for a request. The base answers with the queued statuses, then 200.
        /// </summary>
        /// <param name="request">Request.</param>
        /// <returns>Status.</returns>
        protected virtual int Status(FakeRequest request)
        {
            int status;
            return _Statuses.TryDequeue(out status) ? status : 200;
        }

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
                FakeRequest request = new FakeRequest
                {
                    Method = context.Request.HttpMethod,
                    Path = context.Request.Url!.AbsolutePath,
                    ContentType = context.Request.ContentType
                };
                foreach (string? key in context.Request.QueryString.AllKeys)
                {
                    if (key != null) request.Query[key] = context.Request.QueryString[key] ?? String.Empty;
                }

                foreach (string? key in context.Request.Headers.AllKeys)
                {
                    if (key != null) request.Headers[key] = context.Request.Headers[key] ?? String.Empty;
                }

                using (MemoryStream buffer = new MemoryStream())
                {
                    await context.Request.InputStream.CopyToAsync(buffer, CancellationToken.None).ConfigureAwait(false);
                    request.Body = buffer.ToArray();
                }

                lock (_Requests)
                {
                    _Requests.Add(request);
                }

                if (DelayMs > 0) await Task.Delay(DelayMs, CancellationToken.None).ConfigureAwait(false);
                int status = Status(request);
                context.Response.StatusCode = status;
                if (status >= 300 && status < 400) context.Response.Headers["Location"] = BaseUrl + "/moved";
                byte[] body = Encoding.UTF8.GetBytes(status < 300 ? "{\"ok\":true}" : "{\"error\":\"status " + status + "\"}");
                context.Response.ContentType = "application/json";
                await context.Response.OutputStream.WriteAsync(body, CancellationToken.None).ConfigureAwait(false);
                context.Response.Close();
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
    }
}

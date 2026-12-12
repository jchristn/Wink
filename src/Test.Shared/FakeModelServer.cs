namespace Test.Shared
{
    using System;
    using System.IO;
    using System.Net;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// A small server with the OpenAI Chat Completions API. It repeats a wrong key in its error, as some providers do,
    /// and never answers below /slow.
    /// </summary>
    public sealed class FakeModelServer : IDisposable
    {
        /// <summary>
        /// Base URL.
        /// </summary>
        public string BaseUrl { get; }

        private readonly string _Key;
        private readonly HttpListener _Listener = new HttpListener();
        private volatile bool _Stopped = false;

        /// <summary>
        /// Start the server.
        /// </summary>
        /// <param name="key">Key that it accepts as a bearer token, an x-model-key header, or a key query parameter.</param>
        public FakeModelServer(string key)
        {
            _Key = key;
            BaseUrl = "http://127.0.0.1:" + ServerFixture.FreePort();
            _Listener.Prefixes.Add(BaseUrl + "/");
            _Listener.Start();
            _ = Task.Run(AcceptAsync);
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
            string path = context.Request.Url!.AbsolutePath;
            if (path.StartsWith("/slow", StringComparison.Ordinal)) return;

            string? key = context.Request.Headers["x-model-key"] ?? context.Request.QueryString["key"] ?? context.Request.Headers["Authorization"]?.Replace("Bearer ", String.Empty);
            string body;
            if (key != _Key)
            {
                context.Response.StatusCode = 401;
                body = JsonSerializer.Serialize(new { error = new { message = "Wrong key: " + key } });
            }
            else if (path.EndsWith("/chat/completions", StringComparison.Ordinal))
            {
                using (StreamReader reader = new StreamReader(context.Request.InputStream))
                using (JsonDocument request = JsonDocument.Parse(await reader.ReadToEndAsync(CancellationToken.None).ConfigureAwait(false)))
                {
                    bool picture = request.RootElement.GetRawText().Contains("data:image/jpeg;base64,", StringComparison.Ordinal);
                    string text = "model " + request.RootElement.GetProperty("model").GetString() + ", picture " + (picture ? "yes" : "no");
                    context.Response.ContentType = "text/event-stream";
                    body = "data: " + JsonSerializer.Serialize(new { choices = new object[] { new { index = 0, delta = new { content = text }, finish_reason = "stop" } } }) + "\n\ndata: [DONE]\n\n";
                }
            }
            else body = "{\"object\":\"list\",\"data\":[]}";

            await context.Response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes(body), CancellationToken.None).ConfigureAwait(false);
            context.Response.Close();
        }
    }
}

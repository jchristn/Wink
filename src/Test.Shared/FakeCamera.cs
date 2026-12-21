namespace Test.Shared
{
    using System;
    using System.Collections.Concurrent;
    using System.Diagnostics;
    using System.IO;
    using System.Net;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Media;

    /// <summary>
    /// An HTTP server that streams generated video like a camera: /still.ts never changes, /moving.ts always moves,
    /// /burst.ts moves and sends its first 12 seconds at once, like a camera after a network stall, and /secure.ts needs
    /// the user name "viewer" and the password "p@ss/word".
    /// </summary>
    public sealed class FakeCamera : IDisposable
    {
        #region Public-Members

        /// <summary>
        /// Address, without a path.
        /// </summary>
        public string BaseUrl { get; }

        #endregion

        #region Private-Members

        private readonly HttpListener _Listener = new HttpListener();
        private readonly ConcurrentDictionary<int, Process> _Processes = new ConcurrentDictionary<int, Process>();
        private volatile bool _Stopped = false;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Start.
        /// </summary>
        public FakeCamera()
        {
            BaseUrl = "http://127.0.0.1:" + ServerFixture.FreePort();
            _Listener.Prefixes.Add(BaseUrl + "/");
            _Listener.Start();
            _ = Task.Run(AcceptAsync);
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Cut every open stream, like a camera that loses power, and refuse new ones.
        /// </summary>
        public void Dispose()
        {
            if (_Stopped) return;
            _Stopped = true;
            foreach (Process process in _Processes.Values) Kill(process);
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
            string path = context.Request.Url!.AbsolutePath;
            string expected = "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("viewer:p@ss/word"));
            if (path == "/secure.ts" && context.Request.Headers["Authorization"] != expected)
            {
                context.Response.StatusCode = 401;
                context.Response.Headers["WWW-Authenticate"] = "Basic realm=\"camera\"";
                context.Response.Close();
                return;
            }

            string? source = path == "/still.ts" ? "color=c=gray:size=640x360:rate=10" : path == "/moving.ts" || path == "/secure.ts" || path == "/burst.ts" ? "testsrc2=size=640x360:rate=10" : path == "/small.ts" ? "testsrc2=size=320x180:rate=10" : null;
            if (source == null)
            {
                context.Response.StatusCode = 404;
                context.Response.Close();
                return;
            }

            ProcessStartInfo start = new ProcessStartInfo("ffmpeg") { RedirectStandardOutput = true, UseShellExecute = false };
            if (path == "/burst.ts") start.ArgumentList.Add("-readrate_initial_burst");
            if (path == "/burst.ts") start.ArgumentList.Add("12");
            foreach (string argument in new string[] { "-nostdin", "-v", "quiet", "-re", "-f", "lavfi", "-i", source, "-c:v", "libx264", "-preset", "ultrafast", "-tune", "zerolatency", "-g", "10", "-pix_fmt", "yuv420p", "-f", "mpegts", "-" })
            {
                start.ArgumentList.Add(argument);
            }

            // Its standard output is read while it runs.
            PipeThreads.Reserve(1);
            using (Process process = Process.Start(start)!)
            {
                _Processes[process.Id] = process;
                try
                {
                    context.Response.ContentType = "video/mp2t";
                    context.Response.SendChunked = true;
                    await process.StandardOutput.BaseStream.CopyToAsync(context.Response.OutputStream, 4096, CancellationToken.None).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is IOException || ex is HttpListenerException || ex is ObjectDisposedException)
                {
                }
                finally
                {
                    Kill(process);
                    _Processes.TryRemove(process.Id, out _);
                    context.Response.Abort();
                    PipeThreads.Release(1);
                }
            }
        }

        private static void Kill(Process process)
        {
            try
            {
                process.Kill();
            }
            catch (InvalidOperationException)
            {
            }
        }

        #endregion
    }
}

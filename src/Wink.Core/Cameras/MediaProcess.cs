namespace Wink.Core.Cameras
{
    using System;
    using System.Collections.Generic;
    using System.ComponentModel;
    using System.Diagnostics;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Exceptions;
    using Wink.Core.Media;

    /// <summary>
    /// A long-running ffmpeg process. Keeps the last error lines, reports progress, and stops cleanly so the open file is finished.
    /// </summary>
    public class MediaProcess : IDisposable
    {
        #region Public-Members

        /// <summary>
        /// Standard output.
        /// </summary>
        public Stream Output
        {
            get
            {
                return _Process.StandardOutput.BaseStream;
            }
        }

        /// <summary>
        /// Standard output as text. Use either this or Output, not both.
        /// </summary>
        public StreamReader OutputText
        {
            get
            {
                return _Process.StandardOutput;
            }
        }

        /// <summary>
        /// True when the process has ended.
        /// </summary>
        public bool HasExited
        {
            get
            {
                return _Process.HasExited;
            }
        }

        /// <summary>
        /// When media was last processed, or null when none has been.
        /// </summary>
        public DateTime? LastProgressUtc
        {
            get
            {
                long ticks = Interlocked.Read(ref _LastProgressTicks);
                return ticks == 0 ? null : new DateTime(ticks, DateTimeKind.Utc);
            }
        }

        /// <summary>
        /// Last error lines, without credentials.
        /// </summary>
        public string LastError
        {
            get
            {
                lock (_Errors)
                {
                    return _Errors.Count < 1 ? "The stream ended." : StreamUrl.Redact(String.Join(" ", _Errors));
                }
            }
        }

        #endregion

        #region Private-Members

        private const string _ProgressPrefix = "out_time_us=";

        private readonly Process _Process;
        private readonly Queue<string> _Errors = new Queue<string>();
        private readonly Action? _OnProgress;
        private long _LastProgressTicks = 0;
        private string _LastProgressValue = String.Empty;
        private bool _Disposed = false;

        // Standard output and standard error are read while the process runs.
        private const int _Pipes = 2;

        #endregion

        #region Constructors-and-Factories

        private MediaProcess(Process process, Action? onProgress)
        {
            _Process = process;
            _OnProgress = onProgress;
        }

        /// <summary>
        /// Start ffmpeg.
        /// </summary>
        /// <param name="ffmpegPath">Path to ffmpeg.</param>
        /// <param name="arguments">Arguments after the common ones.</param>
        /// <param name="onProgress">Called each time ffmpeg reports that it processed more media, or null.</param>
        /// <returns>Running process.</returns>
        /// <exception cref="MediaProcessingException">Thrown when ffmpeg cannot be started.</exception>
        public static MediaProcess Start(string ffmpegPath, IEnumerable<string> arguments, Action? onProgress = null)
        {
            if (arguments == null) throw new ArgumentNullException(nameof(arguments));

            ProcessStartInfo info = new ProcessStartInfo(ffmpegPath)
            {
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            // Segment names contain the time, which ffmpeg formats in the local zone.
            info.Environment["TZ"] = "UTC0";
            foreach (string argument in new string[] { "-hide_banner", "-loglevel", "error", "-nostats", "-progress", "pipe:2" }) info.ArgumentList.Add(argument);
            foreach (string argument in arguments) info.ArgumentList.Add(argument);

            Process process = new Process { StartInfo = info };
            MediaProcess result = new MediaProcess(process, onProgress);
            process.ErrorDataReceived += (sender, e) => result.OnErrorLine(e.Data);
            PipeThreads.Reserve(_Pipes);
            try
            {
                process.Start();
            }
            catch (Win32Exception ex)
            {
                PipeThreads.Release(_Pipes);
                process.Dispose();
                throw new MediaProcessingException("Unable to start '" + ffmpegPath + "'. Is it installed and on the PATH? " + ex.Message, ex);
            }

            process.BeginErrorReadLine();
            return result;
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Wait for the process to end.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public Task WaitAsync(CancellationToken token = default)
        {
            return _Process.WaitForExitAsync(token);
        }

        /// <summary>
        /// Ask ffmpeg to finish, and end it if it does not.
        /// </summary>
        /// <param name="timeoutMs">Milliseconds to wait before ending it.</param>
        /// <returns>Task.</returns>
        public async Task StopAsync(int timeoutMs = 4000)
        {
            if (_Process.HasExited) return;

            try
            {
                await _Process.StandardInput.WriteAsync('q').ConfigureAwait(false);
                await _Process.StandardInput.FlushAsync().ConfigureAwait(false);
            }
            catch (IOException)
            {
            }
            catch (InvalidOperationException)
            {
            }

            using (CancellationTokenSource timeout = new CancellationTokenSource(timeoutMs))
            {
                try
                {
                    await _Process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    Kill();
                }
            }
        }

        /// <summary>
        /// End the process now.
        /// </summary>
        public void Kill()
        {
            try
            {
                if (!_Process.HasExited) _Process.Kill(true);
            }
            catch (InvalidOperationException)
            {
            }
            catch (Win32Exception)
            {
            }
        }

        /// <summary>
        /// End the process and release it.
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        #endregion

        #region Protected-Methods

        /// <summary>
        /// End the process and release it.
        /// </summary>
        /// <param name="disposing">True when called from Dispose.</param>
        protected virtual void Dispose(bool disposing)
        {
            if (_Disposed) return;
            if (disposing)
            {
                Kill();
                _Process.Dispose();
                PipeThreads.Release(_Pipes);
            }

            _Disposed = true;
        }

        #endregion

        #region Private-Methods

        private void OnErrorLine(string? line)
        {
            if (String.IsNullOrWhiteSpace(line)) return;

            int equals = line.IndexOf('=');
            if (equals > 0 && line.IndexOf(' ') < 0 || line.StartsWith("bitrate=", StringComparison.Ordinal) || line.StartsWith("speed=", StringComparison.Ordinal) || line.StartsWith("total_size=", StringComparison.Ordinal))
            {
                // ffmpeg repeats the same time while a stream is stalled, so only a new value counts.
                if (!line.StartsWith(_ProgressPrefix, StringComparison.Ordinal)) return;
                string value = line.Substring(_ProgressPrefix.Length);
                long time;
                if (value == _LastProgressValue || !Int64.TryParse(value, out time) || time <= 0) return;
                _LastProgressValue = value;
                Interlocked.Exchange(ref _LastProgressTicks, DateTime.UtcNow.Ticks);
                _OnProgress?.Invoke();
                return;
            }

            lock (_Errors)
            {
                _Errors.Enqueue(line.Trim());
                while (_Errors.Count > 4) _Errors.Dequeue();
            }
        }

        #endregion
    }
}

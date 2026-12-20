namespace Wink.Core.Cameras
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Exceptions;
    using Wink.Core.Models;
    using Wink.Core.Responses;

    /// <summary>
    /// Starts a live stream when someone watches a camera and stops it when nobody does. Viewers of the same camera share one stream.
    /// </summary>
    public class LiveStreamManager
    {
        #region Public-Members

        /// <summary>
        /// Playlist file name.
        /// </summary>
        public const string Playlist = "index.m3u8";

        /// <summary>
        /// Streams running.
        /// </summary>
        public int Count
        {
            get
            {
                return _Streams.Count;
            }
        }

        #endregion

        #region Private-Members

        private const int _StartTimeoutMs = 20000;

        private static readonly Regex _FileName = new Regex("^(index\\.m3u8|seg[0-9]{1,10}\\.ts)$", RegexOptions.Compiled);

        private readonly ICameraHost _Host;
        private readonly ConcurrentDictionary<string, LiveStream> _Streams = new ConcurrentDictionary<string, LiveStream>(StringComparer.Ordinal);
        private readonly SemaphoreSlim _Lock = new SemaphoreSlim(1, 1);

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate and remove files left by a previous run.
        /// </summary>
        /// <param name="host">Shared services.</param>
        public LiveStreamManager(ICameraHost host)
        {
            _Host = host ?? throw new ArgumentNullException(nameof(host));
            MediaStorage.DeleteDirectory(_Host.Storage.LiveDirectory);
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Make sure a camera is streaming, and wait until the playlist can be read.
        /// </summary>
        /// <param name="camera">Camera.</param>
        /// <param name="highQuality">True for the full-quality stream, false for the low-resolution one.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Key of the stream, for ReadFileAsync.</returns>
        /// <exception cref="MediaProcessingException">Thrown when the camera cannot be streamed.</exception>
        public async Task<string> EnsureAsync(Camera camera, bool highQuality, CancellationToken token = default)
        {
            if (camera == null) throw new ArgumentNullException(nameof(camera));

            bool same = String.IsNullOrWhiteSpace(camera.SubStreamUrl) || String.IsNullOrWhiteSpace(camera.MainStreamUrl);
            string key = camera.Id + (highQuality || same ? "-main" : "-sub");
            return await WaitAsync(key, camera, highQuality, token).ConfigureAwait(false);
        }

        /// <summary>
        /// Stream a camera that is not set up yet, with credentials that are not stored, so that the person setting it up can see
        /// which camera it is. The stream is kept apart from the live view of the camera and stops when the camera is started.
        /// </summary>
        /// <param name="camera">Camera with its streams and credentials filled in. Not stored.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Key of the stream, for ReadFileAsync.</returns>
        /// <exception cref="MediaProcessingException">Thrown when the camera cannot be streamed.</exception>
        public async Task<string> EnsurePreviewAsync(Camera camera, CancellationToken token = default)
        {
            if (camera == null) throw new ArgumentNullException(nameof(camera));

            // A preview with other credentials must not reuse a stream that was opened with the old ones.
            string key = camera.Id + "-preview";
            LiveStream? existing;
            if (_Streams.TryGetValue(key, out existing)) await RemoveAsync(key, existing).ConfigureAwait(false);
            return await WaitAsync(key, camera, false, token).ConfigureAwait(false);
        }

        /// <summary>
        /// Read a playlist or segment.
        /// </summary>
        /// <param name="key">Stream key.</param>
        /// <param name="fileName">File name.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>File contents, or null when the stream or file is gone.</returns>
        public async Task<byte[]?> ReadFileAsync(string key, string fileName, CancellationToken token = default)
        {
            LiveStream? stream;
            if (!_FileName.IsMatch(fileName) || !_Streams.TryGetValue(key, out stream)) return null;
            stream.LastAccessUtc = DateTime.UtcNow;

            try
            {
                return await File.ReadAllBytesAsync(Path.Combine(stream.Directory, fileName), token).ConfigureAwait(false);
            }
            catch (FileNotFoundException)
            {
                return null;
            }
            catch (DirectoryNotFoundException)
            {
                return null;
            }
        }

        /// <summary>
        /// Stop streams that nobody is watching or that have ended.
        /// </summary>
        /// <returns>Task.</returns>
        public async Task SweepAsync()
        {
            DateTime cutoff = DateTime.UtcNow.AddSeconds(-_Host.Settings.LiveView.IdleTimeoutSeconds);
            foreach (KeyValuePair<string, LiveStream> kvp in _Streams.ToArray())
            {
                if (kvp.Value.Process.HasExited || kvp.Value.LastAccessUtc < cutoff) await RemoveAsync(kvp.Key, kvp.Value).ConfigureAwait(false);
            }
        }

        /// <summary>
        /// Stop every stream of a camera.
        /// </summary>
        /// <param name="cameraId">Camera identifier, or null for every camera.</param>
        /// <returns>Task.</returns>
        public async Task StopAsync(string? cameraId)
        {
            foreach (KeyValuePair<string, LiveStream> kvp in _Streams.ToArray())
            {
                if (cameraId == null || kvp.Value.CameraId == cameraId) await RemoveAsync(kvp.Key, kvp.Value).ConfigureAwait(false);
            }
        }

        #endregion

        #region Private-Methods

        private async Task<string> WaitAsync(string key, Camera camera, bool highQuality, CancellationToken token)
        {
            LiveStream stream = await StartAsync(key, camera, highQuality, token).ConfigureAwait(false);
            stream.LastAccessUtc = DateTime.UtcNow;

            string playlist = Path.Combine(stream.Directory, Playlist);
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(_StartTimeoutMs);
            while (!File.Exists(playlist))
            {
                bool exited = stream.Process.HasExited;
                if (exited || DateTime.UtcNow > deadline)
                {
                    string reason = exited ? stream.Process.LastError : "The camera sent no video in time.";
                    await RemoveAsync(key, stream).ConfigureAwait(false);
                    throw new MediaProcessingException("Live view could not start. " + reason);
                }

                await Task.Delay(100, token).ConfigureAwait(false);
            }

            return key;
        }

        private async Task<LiveStream> StartAsync(string key, Camera camera, bool highQuality, CancellationToken token)
        {
            LiveStream? existing;
            if (_Streams.TryGetValue(key, out existing) && !existing.Process.HasExited) return existing;

            string url = highQuality ? CameraStreams.Main(camera, _Host.Protector) : CameraStreams.Sub(camera, _Host.Protector);
            StreamTestResult test = await _Host.Inspector.TestAsync(url, token).ConfigureAwait(false);
            if (!test.Success) throw new MediaProcessingException("Live view could not start. " + test.Message);

            await _Lock.WaitAsync(token).ConfigureAwait(false);
            try
            {
                if (_Streams.TryGetValue(key, out existing))
                {
                    if (!existing.Process.HasExited) return existing;
                    await RemoveAsync(key, existing).ConfigureAwait(false);
                }

                int limit = _Host.Settings.LiveView.MaxStreams;
                if (_Streams.Count >= limit) throw new InvalidOperationException("The limit of " + limit + " live streams is reached. Close one, or raise LiveView.MaxStreams in settings.");

                string directory = Path.Combine(_Host.Storage.LiveDirectory, key + "-" + Guid.NewGuid().ToString("N").Substring(0, 8));
                Directory.CreateDirectory(directory);
                MediaProcess process = MediaProcess.Start(_Host.Settings.Media.FfmpegPath, Arguments(url, test, directory));
                LiveStream stream = new LiveStream(camera.Id, directory, process);
                _Streams[key] = stream;
                _Host.Logging.Info("[LiveView] started " + camera.Name);
                return stream;
            }
            finally
            {
                _Lock.Release();
            }
        }

        private List<string> Arguments(string url, StreamTestResult test, string directory)
        {
            string seconds = _Host.Settings.LiveView.SegmentSeconds.ToString(CultureInfo.InvariantCulture);
            List<string> args = StreamUrl.InputArguments(url);
            args.AddRange(new string[] { "-map", "0:v:0", "-map", "0:a:0?" });

            // Every browser plays H.264. Anything else, such as H.265, is converted.
            if (test.VideoCodec == "h264") args.AddRange(new string[] { "-c:v", "copy" });
            else args.AddRange(new string[] { "-c:v", "libx264", "-preset", "veryfast", "-tune", "zerolatency", "-pix_fmt", "yuv420p", "-vf", "scale='min(1280,iw)':-2", "-force_key_frames", "expr:gte(t,n_forced*" + seconds + ")" });

            // The playlist keeps about 20 pieces, and pieces that left it stay a while longer, so a player on a slow or
            // changing connection (a phone) that falls behind finds them instead of failing.
            args.AddRange(new string[]
            {
                "-c:a", "aac", "-b:a", "64k", "-f", "hls", "-hls_time", seconds, "-hls_list_size", "20", "-hls_delete_threshold", "10",
                "-hls_flags", "delete_segments+omit_endlist+independent_segments+temp_file", "-hls_segment_filename", Path.Combine(directory, "seg%d.ts"), Path.Combine(directory, Playlist)
            });
            return args;
        }

        private async Task RemoveAsync(string key, LiveStream stream)
        {
            if (!((ICollection<KeyValuePair<string, LiveStream>>)_Streams).Remove(new KeyValuePair<string, LiveStream>(key, stream))) return;
            await stream.Process.StopAsync(2000).ConfigureAwait(false);
            stream.Process.Dispose();
            try
            {
                MediaStorage.DeleteDirectory(stream.Directory);
            }
            catch (IOException ex)
            {
                _Host.Logging.Debug("[LiveView] could not remove files: " + ex.Message);
            }
        }

        #endregion
    }
}

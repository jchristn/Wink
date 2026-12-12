namespace Wink.Core.Cameras
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Exceptions;
    using Wink.Core.Media;
    using Wink.Core.Responses;
    using Wink.Core.Serialization;
    using Wink.Core.Settings;

    /// <summary>
    /// Short ffmpeg and ffprobe operations: test a stream, take a snapshot, and finish a recorded segment.
    /// </summary>
    public class StreamInspector
    {
        #region Private-Members

        private readonly Func<WinkSettings> _Settings;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="settings">Current settings.</param>
        public StreamInspector(Func<WinkSettings> settings)
        {
            _Settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Version line that ffmpeg prints.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Version, or null when ffmpeg is missing.</returns>
        public Task<string?> FfmpegVersionAsync(CancellationToken token = default)
        {
            return Runner().GetFfmpegVersionAsync(token);
        }

        /// <summary>
        /// Open a stream and describe it. Never throws for an unreachable camera.
        /// </summary>
        /// <param name="url">Stream URL, with credentials when the camera needs them.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Result.</returns>
        public async Task<StreamTestResult> TestAsync(string url, CancellationToken token = default)
        {
            List<string> args = new List<string> { "-v", "error", "-show_entries", "stream=codec_type,codec_name,width,height,avg_frame_rate", "-of", "json" };
            args.AddRange(StreamUrl.InputArguments(url));

            try
            {
                FfmpegResult result = await Runner().RunFfprobeCheckedAsync("test", args, token).ConfigureAwait(false);
                FfprobeOutput output = WinkSerializer.Deserialize<FfprobeOutput>(result.StandardOutput) ?? new FfprobeOutput();
                FfprobeStream? video = output.Streams.FirstOrDefault(s => s.CodecType == "video");
                if (video == null) return new StreamTestResult { Message = "The stream opened but has no video." };
                return new StreamTestResult
                {
                    Success = true,
                    VideoCodec = video.CodecName,
                    Width = video.Width,
                    Height = video.Height,
                    FramesPerSecond = ParseRate(video.AvgFrameRate),
                    AudioCodec = output.Streams.FirstOrDefault(s => s.CodecType == "audio")?.CodecName
                };
            }
            catch (MediaProcessingException ex)
            {
                return new StreamTestResult { Message = Explain(ex.Message) };
            }
            catch (JsonException ex)
            {
                return new StreamTestResult { Message = "ffprobe returned unreadable output: " + ex.Message };
            }
        }

        /// <summary>
        /// Turn what ffmpeg reports into a sentence for people. Keeps the text, without credentials, when the cause is not known.
        /// </summary>
        /// <param name="error">Error from ffmpeg or ffprobe.</param>
        /// <returns>Explanation.</returns>
        public static string Explain(string? error)
        {
            string text = StreamUrl.Redact(error ?? String.Empty);
            if (Has(text, "returned 401", "returned 403", "failed: 401", "failed: 403", "Unauthorized", "authorization failed")) return "The camera refused the user name or password.";
            if (Has(text, "returned 404", "failed: 404")) return "The camera answered, but has no video at this stream address.";
            if (Has(text, "timed out", "No route to host", "Host is unreachable", "Network is unreachable")) return "The camera does not answer. Check its power and network cable.";
            if (Has(text, "Connection refused")) return "The camera answered, but its video service is off. It may be starting.";
            if (Has(text, "Failed to resolve", "Name or service not known")) return "The address of the camera was not found.";
            return text;
        }

        /// <summary>
        /// Take one picture from a stream.
        /// </summary>
        /// <param name="url">Stream URL, with credentials when the camera needs them.</param>
        /// <param name="file">File to write. Its directory is created when missing.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="MediaProcessingException">Thrown when no picture could be taken.</exception>
        public async Task SnapshotAsync(string url, string file, CancellationToken token = default)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
            List<string> args = new List<string> { "-hide_banner", "-nostdin", "-loglevel", "error", "-y" };
            args.AddRange(StreamUrl.InputArguments(url));
            args.AddRange(new string[] { "-map", "0:v:0", "-frames:v", "1", "-vf", "scale='min(1280,iw)':-2", "-q:v", "4", "-f", "image2", "-update", "1", file });

            try
            {
                await Runner().RunFfmpegCheckedAsync("snapshot", args, token).ConfigureAwait(false);
            }
            catch (MediaProcessingException ex)
            {
                throw new MediaProcessingException(StreamUrl.Redact(ex.Message), ex);
            }

            if (!File.Exists(file)) throw new MediaProcessingException("The camera sent no picture.");
        }

        /// <summary>
        /// Rewrite a raw segment so that players can seek in it, without re-encoding.
        /// </summary>
        /// <param name="source">Raw segment. A segment cut short by a crash is accepted.</param>
        /// <param name="target">File to write. Its directory is created when missing.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Length in milliseconds, or 0 when the segment holds no video.</returns>
        public async Task<long> FinishSegmentAsync(string source, string target, CancellationToken token = default)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(target))!);
            FfmpegRunner runner = Runner(120000);
            try
            {
                List<string> args = new List<string> { "-hide_banner", "-nostdin", "-loglevel", "error", "-y", "-i", source, "-map", "0", "-c", "copy" };
                args.AddRange(await TagArgumentsAsync(runner, source, token).ConfigureAwait(false));

                // Fragments that start with key frames, and an index of them at the front, let a player start anywhere.
                args.AddRange(new string[] { "-movflags", "+frag_keyframe+empty_moov+default_base_moof+global_sidx", "-f", "mp4", target });
                await runner.RunFfmpegCheckedAsync("finish", args, token).ConfigureAwait(false);

                RecordingIndex? index = await RecordingIndex.ReadAsync(target, token).ConfigureAwait(false);
                return index == null ? 0 : (long)(index.DurationSeconds * 1000);
            }
            catch (MediaProcessingException)
            {
                if (File.Exists(target)) File.Delete(target);
                return 0;
            }
        }

        /// <summary>
        /// Join recordings into one MP4 file without converting them.
        /// </summary>
        /// <param name="list">Lines of an ffconcat script.</param>
        /// <param name="target">File to write.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Length in milliseconds.</returns>
        /// <exception cref="MediaProcessingException">Thrown when the recordings cannot be joined.</exception>
        public async Task<long> JoinAsync(IReadOnlyList<string> list, string target, CancellationToken token = default)
        {
            if (list == null) throw new ArgumentNullException(nameof(list));
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(target))!);
            string script = target + ".txt";
            FfmpegRunner runner = Runner(3600000);
            try
            {
                await File.WriteAllLinesAsync(script, list, token).ConfigureAwait(false);
                List<string> args = new List<string> { "-hide_banner", "-nostdin", "-loglevel", "error", "-y", "-f", "concat", "-safe", "0", "-i", script, "-map", "0", "-c", "copy" };
                args.AddRange(await TagArgumentsAsync(runner, script, token, "-f", "concat", "-safe", "0").ConfigureAwait(false));
                args.AddRange(new string[] { "-movflags", "+faststart", "-f", "mp4", target });
                await runner.RunFfmpegCheckedAsync("join", args, token).ConfigureAwait(false);

                FfmpegResult result = await runner.RunFfprobeCheckedAsync("duration", new string[]
                {
                    "-v", "error", "-show_entries", "format=duration", "-of", "json", target
                }, token).ConfigureAwait(false);

                double seconds;
                string? duration = WinkSerializer.Deserialize<FfprobeOutput>(result.StandardOutput)?.Format?.Duration;
                return Double.TryParse(duration, NumberStyles.Float, CultureInfo.InvariantCulture, out seconds) ? (long)(seconds * 1000) : 0;
            }
            finally
            {
                if (File.Exists(script)) File.Delete(script);
            }
        }

        #endregion

        #region Private-Methods

        private FfmpegRunner Runner(int? timeoutMs = null)
        {
            MediaSettings media = _Settings().Media;
            return new FfmpegRunner(media.FfmpegPath, media.FfprobePath, timeoutMs ?? media.ProbeTimeoutMs);
        }

        private static async Task<string[]> TagArgumentsAsync(FfmpegRunner runner, string source, CancellationToken token, params string[] input)
        {
            List<string> args = new List<string> { "-v", "error", "-select_streams", "v:0", "-show_entries", "stream=codec_name", "-of", "json" };
            args.AddRange(input);
            args.Add(source);
            FfmpegResult result = await runner.RunFfprobeCheckedAsync("codec", args, token).ConfigureAwait(false);
            bool hevc = (WinkSerializer.Deserialize<FfprobeOutput>(result.StandardOutput)?.Streams.FirstOrDefault()?.CodecName) == "hevc";

            // Apple devices and Safari play H.265 only with this tag.
            return hevc ? new string[] { "-tag:v", "hvc1" } : Array.Empty<string>();
        }

        private static bool Has(string text, params string[] parts)
        {
            return parts.Any(p => text.Contains(p, StringComparison.OrdinalIgnoreCase));
        }

        private static double ParseRate(string? rate)
        {
            string[] parts = (rate ?? String.Empty).Split('/');
            double numerator;
            double denominator;
            if (parts.Length != 2
                || !Double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out numerator)
                || !Double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out denominator)
                || denominator <= 0) return 0;
            return Math.Round(numerator / denominator, 2);
        }

        #endregion
    }
}

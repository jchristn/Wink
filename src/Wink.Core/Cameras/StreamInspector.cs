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
                return new StreamTestResult { Message = StreamUrl.Redact(ex.Message) };
            }
            catch (JsonException ex)
            {
                return new StreamTestResult { Message = "ffprobe returned unreadable output: " + ex.Message };
            }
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
                await runner.RunFfmpegCheckedAsync("finish", new string[]
                {
                    "-hide_banner", "-nostdin", "-loglevel", "error", "-y", "-i", source, "-map", "0", "-c", "copy", "-movflags", "+faststart", "-f", "mp4", target
                }, token).ConfigureAwait(false);

                FfmpegResult result = await runner.RunFfprobeCheckedAsync("duration", new string[]
                {
                    "-v", "error", "-show_entries", "format=duration", "-of", "json", target
                }, token).ConfigureAwait(false);

                double seconds;
                string? duration = WinkSerializer.Deserialize<FfprobeOutput>(result.StandardOutput)?.Format?.Duration;
                return Double.TryParse(duration, NumberStyles.Float, CultureInfo.InvariantCulture, out seconds) ? (long)(seconds * 1000) : 0;
            }
            catch (MediaProcessingException)
            {
                if (File.Exists(target)) File.Delete(target);
                return 0;
            }
        }

        #endregion

        #region Private-Methods

        private FfmpegRunner Runner(int? timeoutMs = null)
        {
            MediaSettings media = _Settings().Media;
            return new FfmpegRunner(media.FfmpegPath, media.FfprobePath, timeoutMs ?? media.ProbeTimeoutMs);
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

namespace Wink.Core.Cameras
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Database;
    using Wink.Core.Models;
    using Wink.Core.Requests;
    using Wink.Core.Responses;

    /// <summary>
    /// Shows which video exists, and joins recordings into one playlist so that any moment of any day can be played.
    /// </summary>
    public class PlaybackService
    {
        #region Public-Members

        /// <summary>
        /// Longest playlist.
        /// </summary>
        public static readonly TimeSpan MaxPlayback = TimeSpan.FromHours(2);

        /// <summary>
        /// Longest timeline.
        /// </summary>
        public static readonly TimeSpan MaxTimeline = TimeSpan.FromHours(49);

        #endregion

        #region Private-Members

        private const int _MaxSegments = 50000;
        private const double _ChunkSeconds = 4;
        private static readonly TimeSpan _GapTolerance = TimeSpan.FromSeconds(4);

        private readonly DatabaseDriverBase _Database;
        private readonly MediaStorage _Storage;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="storage">File storage.</param>
        public PlaybackService(DatabaseDriverBase database, MediaStorage storage)
        {
            _Database = database ?? throw new ArgumentNullException(nameof(database));
            _Storage = storage ?? throw new ArgumentNullException(nameof(storage));
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// List what exists for a camera.
        /// </summary>
        /// <param name="cameraId">Camera identifier.</param>
        /// <param name="fromUtc">Start.</param>
        /// <param name="toUtc">End, at most 49 hours later. That fits the longest local day.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Timeline.</returns>
        /// <exception cref="ArgumentException">Thrown when the range is not valid.</exception>
        public async Task<TimelineResponse> TimelineAsync(string cameraId, DateTime fromUtc, DateTime toUtc, CancellationToken token = default)
        {
            CheckRange(fromUtc, toUtc, MaxTimeline);

            TimelineResponse response = new TimelineResponse { CameraId = cameraId, FromUtc = fromUtc, ToUtc = toUtc };
            TimeSpanRange? extent = await _Database.Recordings.ExtentAsync(cameraId, token).ConfigureAwait(false);
            response.OldestUtc = extent?.StartUtc;
            response.NewestUtc = extent?.EndUtc;

            foreach (Recording recording in await _Database.Recordings.ReadRangeAsync(cameraId, fromUtc, toUtc, _MaxSegments, token).ConfigureAwait(false))
            {
                response.SizeBytes += recording.SizeBytes;
                TimeSpanRange? last = response.Spans.LastOrDefault();
                if (last != null && recording.StartUtc - last.EndUtc <= _GapTolerance)
                {
                    if (recording.EndUtc > last.EndUtc) last.EndUtc = recording.EndUtc;
                    continue;
                }

                response.Spans.Add(new TimeSpanRange { StartUtc = recording.StartUtc, EndUtc = recording.EndUtc });
            }

            CameraEventQuery query = new CameraEventQuery { CameraId = cameraId, FromUtc = fromUtc, ToUtc = toUtc, MaxResults = 1000, Ordering = Enums.EnumerationOrderEnum.CreatedAscending };
            response.Events = (await _Database.Events.EnumerateAsync(query, token).ConfigureAwait(false)).Objects;
            return response;
        }

        /// <summary>
        /// List the pieces of a playlist, so a player can turn its position into a time of day.
        /// </summary>
        /// <param name="cameraId">Camera identifier.</param>
        /// <param name="fromUtc">Start.</param>
        /// <param name="toUtc">End, at most two hours later.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Pieces. Empty when there is no video in the range.</returns>
        /// <exception cref="ArgumentException">Thrown when the range is not valid.</exception>
        public async Task<List<PlaybackSpan>> SpansAsync(string cameraId, DateTime fromUtc, DateTime toUtc, CancellationToken token = default)
        {
            CheckRange(fromUtc, toUtc, MaxPlayback);
            List<PlaybackSpan> spans = new List<PlaybackSpan>();
            foreach (Recording recording in await _Database.Recordings.ReadRangeAsync(cameraId, fromUtc, toUtc, _MaxSegments, token).ConfigureAwait(false))
            {
                RecordingIndex? index = await IndexAsync(recording, token).ConfigureAwait(false);
                if (index != null) spans.Add(new PlaybackSpan { StartUtc = recording.StartUtc, DurationSeconds = Math.Round(index.DurationSeconds, 3) });
            }

            return spans;
        }

        /// <summary>
        /// Write an HLS playlist. Each entry is a byte range of a recording file, so nothing is converted or copied.
        /// </summary>
        /// <param name="cameraId">Camera identifier.</param>
        /// <param name="fromUtc">Start.</param>
        /// <param name="toUtc">End, at most two hours later.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Playlist, or null when there is no video in the range.</returns>
        public async Task<string?> PlaylistAsync(string cameraId, DateTime fromUtc, DateTime toUtc, CancellationToken token = default)
        {
            CheckRange(fromUtc, toUtc, MaxPlayback);
            StringBuilder body = new StringBuilder();
            double longest = 1;
            foreach (Recording recording in await _Database.Recordings.ReadRangeAsync(cameraId, fromUtc, toUtc, _MaxSegments, token).ConfigureAwait(false))
            {
                RecordingIndex? index = await IndexAsync(recording, token).ConfigureAwait(false);
                if (index == null) continue;

                string name = recording.Id + ".mp4";
                if (body.Length > 0) body.Append("#EXT-X-DISCONTINUITY\n");
                body.Append("#EXT-X-MAP:URI=\"").Append(name).Append("\",BYTERANGE=\"").Append(Number(index.HeaderBytes)).Append("@0\"\n");
                body.Append("#EXT-X-PROGRAM-DATE-TIME:").Append(recording.StartUtc.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture)).Append('\n');

                int i = 0;
                while (i < index.Fragments.Count)
                {
                    long offset = index.Fragments[i].Offset;
                    long size = 0;
                    double seconds = 0;
                    while (i < index.Fragments.Count && (size == 0 || seconds + index.Fragments[i].DurationSeconds <= _ChunkSeconds))
                    {
                        size += index.Fragments[i].Size;
                        seconds += index.Fragments[i].DurationSeconds;
                        i++;
                    }

                    longest = Math.Max(longest, seconds);
                    body.Append("#EXTINF:").Append(seconds.ToString("0.000000", CultureInfo.InvariantCulture)).Append(",\n");
                    body.Append("#EXT-X-BYTERANGE:").Append(Number(size)).Append('@').Append(Number(offset)).Append('\n').Append(name).Append('\n');
                }
            }

            if (body.Length < 1) return null;
            return "#EXTM3U\n#EXT-X-VERSION:7\n#EXT-X-TARGETDURATION:" + Number((long)Math.Ceiling(longest)) + "\n#EXT-X-PLAYLIST-TYPE:VOD\n#EXT-X-INDEPENDENT-SEGMENTS\n" + body + "#EXT-X-ENDLIST\n";
        }

        #endregion

        #region Private-Methods

        private async Task<RecordingIndex?> IndexAsync(Recording recording, CancellationToken token)
        {
            return recording.FilePath == null ? null : await RecordingIndex.ReadAsync(_Storage.Resolve(recording.FilePath), token).ConfigureAwait(false);
        }

        private static void CheckRange(DateTime fromUtc, DateTime toUtc, TimeSpan max)
        {
            if (toUtc <= fromUtc) throw new ArgumentException("ToUtc must be later than FromUtc.");
            if (toUtc - fromUtc > max) throw new ArgumentException("The range can be at most " + max.TotalHours.ToString(CultureInfo.InvariantCulture) + " hours long.");
        }

        private static string Number(long value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        #endregion
    }
}

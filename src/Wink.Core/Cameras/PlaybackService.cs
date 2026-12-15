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

        /// <summary>
        /// How far into the future a playlist can grow. An event lasts 5 minutes at most.
        /// </summary>
        public static readonly TimeSpan MaxFollow = TimeSpan.FromMinutes(10);

        /// <summary>
        /// Start of the names of the parts of a recording that is being written.
        /// </summary>
        public const string OpenPrefix = "open-";

        #endregion

        #region Private-Members

        private const int _MaxSegments = 50000;
        private const double _ChunkSeconds = 4;
        private static readonly TimeSpan _GapTolerance = TimeSpan.FromSeconds(4);

        // Video reaches its file a key frame later than it was recorded. Nothing more comes after this time.
        private static readonly TimeSpan _Arrival = TimeSpan.FromSeconds(30);

        private readonly DatabaseDriverBase _Database;
        private readonly MediaStorage _Storage;
        private readonly OpenRecordings _Open;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="storage">File storage.</param>
        /// <param name="open">Recording files that are being written.</param>
        public PlaybackService(DatabaseDriverBase database, MediaStorage storage, OpenRecordings open)
        {
            _Database = database ?? throw new ArgumentNullException(nameof(database));
            _Storage = storage ?? throw new ArgumentNullException(nameof(storage));
            _Open = open ?? throw new ArgumentNullException(nameof(open));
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
        /// List the pieces of a playlist, so a player can turn its position into a time of day. The recording in progress is
        /// the last one, as far as it is written.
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
            List<PlaybackPiece> pieces = await PiecesAsync(cameraId, fromUtc, toUtc, null, token).ConfigureAwait(false);
            return pieces.Select(p => new PlaybackSpan { StartUtc = p.StartUtc, DurationSeconds = Math.Round(p.DurationSeconds, 3) }).ToList();
        }

        /// <summary>
        /// Whether video of a range can still arrive.
        /// </summary>
        /// <param name="endUtc">End of the video so far, or null without video.</param>
        /// <param name="toUtc">End of the range.</param>
        /// <returns>True when it can.</returns>
        public static bool IsGrowing(DateTime? endUtc, DateTime toUtc)
        {
            return (endUtc == null || endUtc.Value < toUtc) && DateTime.UtcNow < toUtc + _Arrival;
        }

        /// <summary>
        /// Write an HLS playlist. Each entry is a byte range of a recording file, or a part of the file that is being written,
        /// so nothing is converted.
        /// </summary>
        /// <param name="cameraId">Camera identifier.</param>
        /// <param name="fromUtc">Start.</param>
        /// <param name="toUtc">End, at most two hours later.</param>
        /// <param name="viewer">Text that is the same each time one player asks, and different for every player.</param>
        /// <param name="follow">True to leave the playlist open while video of the range still arrives.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Playlist, or null when there is no video in the range.</returns>
        public async Task<string?> PlaylistAsync(string cameraId, DateTime fromUtc, DateTime toUtc, string viewer, bool follow = false, CancellationToken token = default)
        {
            if (String.IsNullOrEmpty(viewer)) throw new ArgumentNullException(nameof(viewer));
            CheckRange(fromUtc, toUtc, MaxPlayback);
            List<PlaybackPiece> pieces = await PiecesAsync(cameraId, fromUtc, toUtc, viewer, token).ConfigureAwait(false);
            if (pieces.Count < 1) return null;

            StringBuilder body = new StringBuilder();

            // A player refuses a growing playlist whose target duration changes, so that one starts at the usual maximum.
            double longest = follow ? _ChunkSeconds : 1;
            foreach (PlaybackPiece piece in pieces)
            {
                if (body.Length > 0) body.Append("#EXT-X-DISCONTINUITY\n");
                string time = "#EXT-X-PROGRAM-DATE-TIME:" + piece.StartUtc.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture) + "\n";
                if (piece.Open != null)
                {
                    body.Append("#EXT-X-MAP:URI=\"").Append(OpenPrefix).Append(piece.Open.Id).Append("-init.mp4\"\n").Append(time);

                    // One entry for each part: joined parts would change when the next one arrives.
                    for (int n = 0; n < piece.Fragments.Count; n++)
                    {
                        longest = Math.Max(longest, piece.Fragments[n].DurationSeconds);
                        AppendLength(body, piece.Fragments[n].DurationSeconds);
                        body.Append(OpenPrefix).Append(piece.Open.Id).Append('-').Append(Number(n)).Append(".mp4\n");
                    }

                    continue;
                }

                string name = piece.Recording!.Id + ".mp4";
                body.Append("#EXT-X-MAP:URI=\"").Append(name).Append("\",BYTERANGE=\"").Append(Number(piece.HeaderBytes)).Append("@0\"\n").Append(time);
                int i = 0;
                while (i < piece.Fragments.Count)
                {
                    long offset = piece.Fragments[i].Offset;
                    long size = 0;
                    double seconds = 0;
                    while (i < piece.Fragments.Count && (size == 0 || seconds + piece.Fragments[i].DurationSeconds <= _ChunkSeconds))
                    {
                        size += piece.Fragments[i].Size;
                        seconds += piece.Fragments[i].DurationSeconds;
                        i++;
                    }

                    longest = Math.Max(longest, seconds);
                    AppendLength(body, seconds);
                    body.Append("#EXT-X-BYTERANGE:").Append(Number(size)).Append('@').Append(Number(offset)).Append('\n').Append(name).Append('\n');
                }
            }

            StringBuilder head = new StringBuilder("#EXTM3U\n#EXT-X-VERSION:7\n#EXT-X-TARGETDURATION:").Append(Number((long)Math.Ceiling(longest)));
            head.Append("\n#EXT-X-PLAYLIST-TYPE:").Append(follow ? "EVENT" : "VOD").Append("\n#EXT-X-INDEPENDENT-SEGMENTS\n");
            if (follow)
            {
                // Without this, players start an open playlist near its end.
                double start = Math.Max(0, (fromUtc - pieces[0].StartUtc).TotalSeconds);
                head.Append("#EXT-X-START:TIME-OFFSET=").Append(start.ToString("0.000", CultureInfo.InvariantCulture)).Append(",PRECISE=YES\n");
            }

            head.Append(body);
            if (!follow || !IsGrowing(pieces[pieces.Count - 1].EndUtc, toUtc)) head.Append("#EXT-X-ENDLIST\n");
            return head.ToString();
        }

        /// <summary>
        /// Read a part of a recording that is being written, or its header.
        /// </summary>
        /// <param name="cameraId">Camera identifier.</param>
        /// <param name="name">Name from the playlist.</param>
        /// <param name="viewer">Viewer that the playlist was made for.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Bytes, or null when there is no such part or the viewer may not read it.</returns>
        public async Task<byte[]?> ReadOpenAsync(string cameraId, string name, string viewer, CancellationToken token = default)
        {
            if (name == null || !name.StartsWith(OpenPrefix, StringComparison.Ordinal) || !name.EndsWith(".mp4", StringComparison.Ordinal)) return null;
            string[] parts = name.Substring(OpenPrefix.Length, name.Length - OpenPrefix.Length - 4).Split('-');
            OpenRecording? open = parts.Length == 2 ? _Open.Find(parts[0]) : null;
            if (open == null || open.CameraId != cameraId) return null;
            if (parts[1] == "init") return open.ReadHeader(viewer);
            int number;
            return Int32.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out number) ? await open.ReadPartAsync(viewer, number, token).ConfigureAwait(false) : null;
        }

        #endregion

        #region Private-Methods

        private async Task<List<PlaybackPiece>> PiecesAsync(string cameraId, DateTime fromUtc, DateTime toUtc, string? viewer, CancellationToken token)
        {
            for (int attempt = 0; ; attempt++)
            {
                // A file can finish between the two reads. Then the recordings are read again.
                bool last = attempt >= 3;
                bool again = false;
                List<Recording> recordings = await _Database.Recordings.ReadRangeAsync(cameraId, fromUtc, toUtc, _MaxSegments, token).ConfigureAwait(false);
                List<PlaybackPiece> pieces = new List<PlaybackPiece>();
                HashSet<string> replaced = new HashSet<string>(StringComparer.Ordinal);
                foreach (OpenRecording open in _Open.OfCamera(cameraId))
                {
                    // A player that started with the raw file keeps it. Everybody else gets the finished recording.
                    string? recordingId = open.RecordingId;
                    bool watching = viewer != null && open.HasViewer(viewer);
                    if (!watching && recordingId != null && recordings.Exists(r => r.Id == recordingId)) continue;
                    if (!watching && open.Kept)
                    {
                        again = true;
                        continue;
                    }

                    PlaybackPiece? piece = await open.ReadAsync(token).ConfigureAwait(false);
                    if (piece == null || piece.StartUtc >= toUtc || piece.EndUtc <= fromUtc) continue;
                    if (viewer != null && !open.TryAddViewer(viewer))
                    {
                        again = true;
                        continue;
                    }

                    if (recordingId != null) replaced.Add(recordingId);
                    List<RecordingFragment> inside = piece.Fragments.Where(f => piece.StartUtc.AddSeconds(f.StartSeconds) < toUtc).ToList();
                    pieces.Add(new PlaybackPiece(piece.StartUtc, inside, null, open));
                }

                if (again && !last) continue;
                foreach (Recording recording in recordings.Where(r => !replaced.Contains(r.Id)))
                {
                    RecordingIndex? index = await IndexAsync(recording, token).ConfigureAwait(false);
                    if (index != null) pieces.Add(new PlaybackPiece(recording.StartUtc, index.Fragments, recording, null, index.HeaderBytes));
                }

                return pieces.OrderBy(p => p.StartUtc).ToList();
            }
        }

        private static void AppendLength(StringBuilder body, double seconds)
        {
            body.Append("#EXTINF:").Append(seconds.ToString("0.000000", CultureInfo.InvariantCulture)).Append(",\n");
        }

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

namespace Wink.Core.Cameras
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Responses;

    /// <summary>
    /// Recordings of each camera's smaller stream, kept next to the main recordings so that recorded video can be watched on
    /// a slow connection. They are plain files: the name of each holds its start and length, so nothing is in the database.
    /// A file is kept only while a main recording covers its time, so whatever removes main recordings (retention, the
    /// storage limit, video without motion, deleting video, deleting a camera) removes these too, at the next sweep.
    /// </summary>
    public class LowRecordings
    {
        #region Public-Members

        /// <summary>
        /// Start of the names of these files in playlists.
        /// </summary>
        public const string NamePrefix = "low-";

        /// <summary>
        /// Top folder, relative to the storage root.
        /// </summary>
        public const string Folder = "low";

        /// <summary>
        /// Bytes that these files used at the last sweep.
        /// </summary>
        public long TotalBytes
        {
            get
            {
                return Interlocked.Read(ref _TotalBytes);
            }
        }

        #endregion

        #region Private-Members

        private const string _StartFormat = "yyyyMMdd'T'HHmmssfff";
        private static readonly Regex _Name = new Regex("^(?<start>[0-9]{8}T[0-9]{9})-(?<ms>[0-9]{1,9})$", RegexOptions.Compiled);

        // A segment is at most an hour long, so one that ends in a range started at most this long before it.
        private static readonly TimeSpan _LongestFile = TimeSpan.FromHours(1);

        private readonly MediaStorage _Storage;
        private long _TotalBytes = 0;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="storage">File storage.</param>
        public LowRecordings(MediaStorage storage)
        {
            _Storage = storage ?? throw new ArgumentNullException(nameof(storage));
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Key of a camera's smaller stream among the recordings that are being written.
        /// </summary>
        /// <param name="cameraId">Camera identifier.</param>
        /// <returns>Key.</returns>
        public static string OpenKey(string cameraId)
        {
            return cameraId + "/low";
        }

        /// <summary>
        /// Folder that a camera's smaller stream is written to before it is finished.
        /// </summary>
        /// <param name="cameraId">Camera identifier.</param>
        /// <returns>Full path.</returns>
        public string IncomingDirectory(string cameraId)
        {
            return Path.Combine(_Storage.IncomingDirectory(cameraId), "low");
        }

        /// <summary>
        /// Finish a raw segment and keep it.
        /// </summary>
        /// <param name="cameraId">Camera identifier.</param>
        /// <param name="rawFile">Raw segment. It is left in place.</param>
        /// <param name="startUtc">Start of the segment.</param>
        /// <param name="inspector">Inspector that rewrites the segment so that players can seek in it.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The recording, or null when the segment holds no video.</returns>
        public async Task<LowRecording?> StoreAsync(string cameraId, string rawFile, DateTime startUtc, StreamInspector inspector, CancellationToken token = default)
        {
            if (String.IsNullOrEmpty(cameraId)) throw new ArgumentNullException(nameof(cameraId));
            if (inspector == null) throw new ArgumentNullException(nameof(inspector));
            string day = DayFolder(cameraId, startUtc);
            string temporary = _Storage.Resolve(day + "/tmp-" + Guid.NewGuid().ToString("N") + ".mp4");
            long durationMs = await inspector.FinishSegmentAsync(rawFile, temporary, token).ConfigureAwait(false);
            if (durationMs < 1)
            {
                if (File.Exists(temporary)) File.Delete(temporary);
                return null;
            }

            string id = startUtc.ToString(_StartFormat, CultureInfo.InvariantCulture) + "-" + durationMs.ToString(CultureInfo.InvariantCulture);
            string relative = day + "/" + id + ".mp4";
            string target = _Storage.Resolve(relative);
            File.Move(temporary, target, true);
            long size = new FileInfo(target).Length;
            Interlocked.Add(ref _TotalBytes, size);
            return new LowRecording(id, cameraId, startUtc, startUtc.AddMilliseconds(durationMs), relative, size);
        }

        /// <summary>
        /// The files of a camera that overlap a range, oldest first.
        /// </summary>
        /// <param name="cameraId">Camera identifier.</param>
        /// <param name="fromUtc">Start.</param>
        /// <param name="toUtc">End.</param>
        /// <returns>Recordings.</returns>
        public List<LowRecording> ReadRange(string cameraId, DateTime fromUtc, DateTime toUtc)
        {
            List<LowRecording> found = new List<LowRecording>();
            if (String.IsNullOrEmpty(cameraId) || toUtc <= fromUtc) return found;
            for (DateTime day = (fromUtc - _LongestFile).Date; day <= toUtc.Date; day = day.AddDays(1))
            {
                string folder = _Storage.Resolve(DayFolder(cameraId, day));
                if (!Directory.Exists(folder)) continue;
                foreach (string file in SafeFiles(folder))
                {
                    LowRecording? recording = Parse(cameraId, file);
                    if (recording != null && recording.StartUtc < toUtc && recording.EndUtc > fromUtc) found.Add(recording);
                }
            }

            return found.OrderBy(r => r.StartUtc).ToList();
        }

        /// <summary>
        /// Find a file by its identifier.
        /// </summary>
        /// <param name="cameraId">Camera identifier.</param>
        /// <param name="id">Identifier.</param>
        /// <returns>The recording, or null when there is no such file.</returns>
        public LowRecording? Find(string cameraId, string id)
        {
            if (String.IsNullOrEmpty(cameraId) || String.IsNullOrEmpty(id)) return null;
            Match match = _Name.Match(id);
            DateTime start;
            if (!match.Success || !DateTime.TryParseExact(match.Groups["start"].Value, _StartFormat, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out start)) return null;
            string full = _Storage.Resolve(DayFolder(cameraId, start) + "/" + id + ".mp4");
            return File.Exists(full) ? Parse(cameraId, full) : null;
        }

        /// <summary>
        /// Delete the files that overlap a range.
        /// </summary>
        /// <param name="cameraId">Camera identifier, or null for every camera.</param>
        /// <param name="fromUtc">Start, or null for the beginning.</param>
        /// <param name="toUtc">End, or null for now.</param>
        /// <returns>Number of files deleted.</returns>
        public int DeleteRange(string? cameraId, DateTime? fromUtc, DateTime? toUtc)
        {
            int deleted = 0;
            DateTime from = fromUtc ?? DateTime.MinValue;
            DateTime to = toUtc ?? DateTime.MaxValue;
            foreach (string camera in cameraId != null ? new List<string> { cameraId } : Cameras())
            {
                foreach (string file in CameraFiles(camera))
                {
                    LowRecording? recording = Parse(camera, file);
                    if (recording == null || recording.StartUtc >= to || recording.EndUtc <= from) continue;
                    if (TryDelete(file)) deleted++;
                }
            }

            return deleted;
        }

        /// <summary>
        /// Delete every file of a camera.
        /// </summary>
        /// <param name="cameraId">Camera identifier.</param>
        public void DeleteCamera(string cameraId)
        {
            if (String.IsNullOrWhiteSpace(cameraId)) throw new ArgumentNullException(nameof(cameraId));
            MediaStorage.DeleteDirectory(_Storage.Resolve(Folder + "/" + cameraId));
        }

        /// <summary>
        /// Remove the files that no main recording covers any more, and count the bytes of the rest.
        /// </summary>
        /// <param name="kept">Times of a camera's main recordings between two times.</param>
        /// <param name="grace">Files that ended more recently than this are kept, because their main recording may not be stored yet.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Number of files removed.</returns>
        public async Task<int> SweepAsync(Func<string, DateTime, DateTime, CancellationToken, Task<List<TimeSpanRange>>> kept, TimeSpan grace, CancellationToken token = default)
        {
            if (kept == null) throw new ArgumentNullException(nameof(kept));
            int removed = 0;
            long total = 0;
            DateTime settled = DateTime.UtcNow - grace;
            foreach (string camera in Cameras())
            {
                foreach (string folder in DayFolders(camera))
                {
                    token.ThrowIfCancellationRequested();
                    List<string> files = SafeFiles(folder).ToList();
                    List<LowRecording> recordings = new List<LowRecording>();
                    foreach (string file in files)
                    {
                        LowRecording? recording = Parse(camera, file);
                        if (recording != null) recordings.Add(recording);
                        else if (Path.GetFileName(file).StartsWith("tmp-", StringComparison.Ordinal) && File.GetLastWriteTimeUtc(file) < settled && TryDelete(file)) removed++;
                    }

                    if (recordings.Count > 0)
                    {
                        DateTime first = recordings.Min(r => r.StartUtc);
                        DateTime last = recordings.Max(r => r.EndUtc);
                        List<TimeSpanRange> covered = await kept(camera, first, last, token).ConfigureAwait(false);
                        foreach (LowRecording recording in recordings)
                        {
                            bool keep = recording.EndUtc > settled || covered.Any(c => c.StartUtc < recording.EndUtc && c.EndUtc > recording.StartUtc);
                            if (keep) total += recording.SizeBytes;
                            else if (TryDelete(_Storage.Resolve(recording.FilePath))) removed++;
                        }
                    }

                    RemoveIfEmpty(folder, 2);
                }

                RemoveIfEmpty(_Storage.Resolve(Folder + "/" + camera), 0);
            }

            Interlocked.Exchange(ref _TotalBytes, total);
            return removed;
        }

        #endregion

        #region Private-Methods

        private static string DayFolder(string cameraId, DateTime utc)
        {
            return Folder + "/" + cameraId + "/" + utc.ToString("yyyy'/'MM'/'dd", CultureInfo.InvariantCulture);
        }

        private LowRecording? Parse(string cameraId, string file)
        {
            Match match = _Name.Match(Path.GetFileNameWithoutExtension(file));
            DateTime start;
            long ms;
            if (!match.Success || !file.EndsWith(".mp4", StringComparison.Ordinal)) return null;
            if (!DateTime.TryParseExact(match.Groups["start"].Value, _StartFormat, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out start)) return null;
            if (!Int64.TryParse(match.Groups["ms"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out ms)) return null;
            long size;
            try
            {
                size = new FileInfo(file).Length;
            }
            catch (IOException)
            {
                return null;
            }

            string id = match.Value;
            return new LowRecording(id, cameraId, start, start.AddMilliseconds(ms), DayFolder(cameraId, start) + "/" + id + ".mp4", size);
        }

        private IEnumerable<string> Cameras()
        {
            string root = _Storage.Resolve(Folder);
            if (!Directory.Exists(root)) return Enumerable.Empty<string>();
            return Directory.GetDirectories(root).Select(d => Path.GetFileName(d)).Where(n => !String.IsNullOrEmpty(n)).ToList();
        }

        private IEnumerable<string> DayFolders(string cameraId)
        {
            string root = _Storage.Resolve(Folder + "/" + cameraId);
            if (!Directory.Exists(root)) return Enumerable.Empty<string>();
            List<string> days = new List<string>();
            try
            {
                foreach (string year in Directory.GetDirectories(root))
                {
                    foreach (string month in Directory.GetDirectories(year))
                    {
                        days.AddRange(Directory.GetDirectories(month));
                    }
                }
            }
            catch (DirectoryNotFoundException)
            {
                // Removed while it was read.
            }

            return days.OrderBy(d => d, StringComparer.Ordinal).ToList();
        }

        private IEnumerable<string> CameraFiles(string cameraId)
        {
            return DayFolders(cameraId).SelectMany(SafeFiles).ToList();
        }

        private static IEnumerable<string> SafeFiles(string folder)
        {
            try
            {
                return Directory.GetFiles(folder, "*.mp4");
            }
            catch (DirectoryNotFoundException)
            {
                return Array.Empty<string>();
            }
        }

        private static bool TryDelete(string file)
        {
            try
            {
                if (File.Exists(file)) File.Delete(file);
                return true;
            }
            catch (IOException)
            {
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }

        private static void RemoveIfEmpty(string folder, int parents)
        {
            try
            {
                if (!Directory.Exists(folder) || Directory.EnumerateFileSystemEntries(folder).Any()) return;
                Directory.Delete(folder);

                // The month and year folders above a day go too when they are empty.
                string? parent = Path.GetDirectoryName(folder);
                for (int i = 0; i < parents && parent != null; i++)
                {
                    if (Directory.EnumerateFileSystemEntries(parent).Any()) break;
                    Directory.Delete(parent);
                    parent = Path.GetDirectoryName(parent);
                }
            }
            catch (IOException)
            {
                // In use or already gone.
            }
            catch (UnauthorizedAccessException)
            {
                // Left for the next sweep.
            }
        }

        #endregion
    }
}

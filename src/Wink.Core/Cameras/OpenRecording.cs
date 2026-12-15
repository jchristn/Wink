namespace Wink.Core.Cameras
{
    using System;
    using System.Buffers.Binary;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// A recording file that ffmpeg is still writing, or that a viewer still reads after its finished copy was stored. It is
    /// a fragmented MP4 file, so the parts that are complete can be played while the rest is written.
    /// Thread safety: safe for concurrent use.
    /// </summary>
    public class OpenRecording
    {
        #region Public-Members

        /// <summary>
        /// Identifier, used in the file names of a playlist.
        /// </summary>
        public string Id { get; } = Guid.NewGuid().ToString("N");

        /// <summary>
        /// Camera identifier.
        /// </summary>
        public string CameraId { get; }

        /// <summary>
        /// Full path of the file.
        /// </summary>
        public string FilePath
        {
            get
            {
                return Volatile.Read(ref _FilePath);
            }
        }

        /// <summary>
        /// Identifier of the finished recording, or null while the file is being written.
        /// </summary>
        public string? RecordingId
        {
            get
            {
                return Volatile.Read(ref _RecordingId);
            }
            set
            {
                Volatile.Write(ref _RecordingId, value);
            }
        }

        /// <summary>
        /// True when the finished recording is stored and this file stays only for the viewers that already play it.
        /// </summary>
        public bool Kept { get; private set; } = false;

        /// <summary>
        /// When a viewer last asked for it.
        /// </summary>
        public DateTime LastUsedUtc { get; private set; } = DateTime.UtcNow;

        #endregion

        #region Private-Members

        private const int _MaxBoxBytes = 4194304;

        private readonly object _State = new object();
        private readonly HashSet<string> _Viewers = new HashSet<string>(StringComparer.Ordinal);
        private readonly SemaphoreSlim _Reading = new SemaphoreSlim(1, 1);
        private readonly List<RecordingFragment> _Fragments = new List<RecordingFragment>();
        private string _FilePath;
        private string? _RecordingId = null;
        private bool _Retired = false;
        private DateTime? _StartUtc;
        private byte[]? _Header = null;
        private FragmentReader? _Reader = null;
        private long _Position = 0;
        private double _Seconds = 0;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="cameraId">Camera identifier.</param>
        /// <param name="filePath">Full path of the file. It may not exist yet.</param>
        /// <param name="startUtc">When the video in it starts, or null to derive it from the file.</param>
        public OpenRecording(string cameraId, string filePath, DateTime? startUtc = null)
        {
            CameraId = cameraId ?? throw new ArgumentNullException(nameof(cameraId));
            _FilePath = filePath ?? throw new ArgumentNullException(nameof(filePath));
            _StartUtc = startUtc;
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Read what is complete so far. Parts that were returned before never change.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Video, or null when nothing can be played yet.</returns>
        public async Task<PlaybackPiece?> ReadAsync(CancellationToken token = default)
        {
            await _Reading.WaitAsync(token).ConfigureAwait(false);
            try
            {
                await ScanAsync(token).ConfigureAwait(false);
                if (_Fragments.Count < 1 || _StartUtc == null) return null;
                return new PlaybackPiece(_StartUtc.Value, _Fragments.ToList(), null, this);
            }
            catch (Exception ex) when (ex is FileNotFoundException || ex is DirectoryNotFoundException)
            {
                // Not created yet, or removed.
                return null;
            }
            finally
            {
                _Reading.Release();
            }
        }

        /// <summary>
        /// Read the header that a player needs before any part.
        /// </summary>
        /// <param name="viewer">Viewer that asks.</param>
        /// <returns>Header, or null when the viewer does not play this file.</returns>
        public byte[]? ReadHeader(string viewer)
        {
            return Touch(viewer) ? _Header : null;
        }

        /// <summary>
        /// Read one part.
        /// </summary>
        /// <param name="viewer">Viewer that asks.</param>
        /// <param name="number">Number of the part, from 0.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Part, or null when the viewer does not play this file or there is no such part.</returns>
        public async Task<byte[]?> ReadPartAsync(string viewer, int number, CancellationToken token = default)
        {
            if (!Touch(viewer)) return null;
            await _Reading.WaitAsync(token).ConfigureAwait(false);
            try
            {
                if (number < 0 || number >= _Fragments.Count) return null;
                byte[] part = new byte[_Fragments[number].Size];
                using (FileStream stream = Open())
                {
                    stream.Seek(_Fragments[number].Offset, SeekOrigin.Begin);
                    int read = await stream.ReadAtLeastAsync(part, part.Length, false, token).ConfigureAwait(false);
                    return read == part.Length ? part : null;
                }
            }
            catch (Exception ex) when (ex is FileNotFoundException || ex is DirectoryNotFoundException)
            {
                return null;
            }
            finally
            {
                _Reading.Release();
            }
        }

        /// <summary>
        /// True when a viewer already plays this file, so it must stay in that viewer's playlist.
        /// </summary>
        /// <param name="viewer">Viewer.</param>
        /// <returns>True when it does.</returns>
        public bool HasViewer(string viewer)
        {
            lock (_State) return _Viewers.Contains(viewer);
        }

        /// <summary>
        /// Add a viewer, which keeps the file until the viewer stops asking for it.
        /// </summary>
        /// <param name="viewer">Viewer.</param>
        /// <returns>False when the file is already gone, and the finished recording takes its place.</returns>
        public bool TryAddViewer(string viewer)
        {
            lock (_State)
            {
                if (_Retired) return false;
                _Viewers.Add(viewer);
                LastUsedUtc = DateTime.UtcNow;
                return true;
            }
        }

        /// <summary>
        /// Close it for new viewers, when it has none.
        /// </summary>
        /// <returns>True when the file can be deleted.</returns>
        internal bool TryRetire()
        {
            lock (_State)
            {
                if (_Viewers.Count > 0) return false;
                _Retired = true;
                return true;
            }
        }

        /// <summary>
        /// Close it for every viewer.
        /// </summary>
        internal void Retire()
        {
            lock (_State)
            {
                _Viewers.Clear();
                _Retired = true;
            }
        }

        /// <summary>
        /// Move the file out of the way of new recordings, for the viewers that still play it.
        /// </summary>
        /// <param name="path">New full path.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        internal async Task KeepAsync(string path, CancellationToken token = default)
        {
            await _Reading.WaitAsync(token).ConfigureAwait(false);
            try
            {
                File.Move(_FilePath, path, true);
                Volatile.Write(ref _FilePath, path);
                Kept = true;
            }
            finally
            {
                _Reading.Release();
            }
        }

        #endregion

        #region Private-Methods

        private bool Touch(string viewer)
        {
            lock (_State)
            {
                if (!_Viewers.Contains(viewer)) return false;
                LastUsedUtc = DateTime.UtcNow;
                return true;
            }
        }

        private FileStream Open()
        {
            return new FileStream(_FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 4096, true);
        }

        private async Task ScanAsync(CancellationToken token)
        {
            using (FileStream stream = Open())
            {
                long length = stream.Length;
                DateTime writtenUtc = File.GetLastWriteTimeUtc(_FilePath);
                long moof = -1;
                double seconds = 0;
                long position = _Position;
                byte[] head = new byte[16];
                while (position + 8 <= length)
                {
                    stream.Seek(position, SeekOrigin.Begin);
                    int read = await stream.ReadAtLeastAsync(head, head.Length, false, token).ConfigureAwait(false);
                    if (read < 8) break;
                    long size = BinaryPrimitives.ReadUInt32BigEndian(head);
                    string type = Encoding.ASCII.GetString(head, 4, 4);
                    if (size == 1 && read >= 16) size = (long)BinaryPrimitives.ReadUInt64BigEndian(head.AsSpan(8));
                    if (size < 8 || position + size > length) break;

                    if (type == "moov" && _Reader == null)
                    {
                        if (position + size > _MaxBoxBytes) break;
                        byte[] header = await ReadBytesAsync(stream, 0, (int)(position + size), token).ConfigureAwait(false);
                        _Reader = new FragmentReader(header);
                        _Header = header;
                        _Position = position + size;
                    }
                    else if (type == "moof")
                    {
                        if (_Reader == null || size > _MaxBoxBytes) break;
                        seconds = _Reader.DurationSeconds(await ReadBytesAsync(stream, position, (int)size, token).ConfigureAwait(false));
                        moof = position;
                    }
                    else if (type == "mdat" && moof >= 0)
                    {
                        // The last part of a file can hold sound without pictures, which is too short to play by itself.
                        if (seconds > 0)
                        {
                            _Fragments.Add(new RecordingFragment(moof, position + size - moof, _Seconds, seconds));
                            _Seconds += seconds;
                        }

                        moof = -1;
                        _Position = position + size;
                    }

                    position += size;
                }

                // ffmpeg writes a part when the next one starts, so the last write is when the video so far ended.
                if (_StartUtc == null && _Fragments.Count > 0) _StartUtc = writtenUtc.AddSeconds(-_Seconds);
            }
        }

        private static async Task<byte[]> ReadBytesAsync(FileStream stream, long offset, int count, CancellationToken token)
        {
            byte[] bytes = new byte[count];
            stream.Seek(offset, SeekOrigin.Begin);
            await stream.ReadExactlyAsync(bytes, token).ConfigureAwait(false);
            return bytes;
        }

        #endregion
    }
}

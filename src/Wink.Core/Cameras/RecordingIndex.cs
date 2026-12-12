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
    /// Where the parts of a recording file are. Recordings are fragmented MP4 files with a segment index (sidx) at the
    /// front, so a player can be sent any few seconds of one without converting it.
    /// </summary>
    public class RecordingIndex
    {
        #region Public-Members

        /// <summary>
        /// Size of the header that a player needs before any fragment.
        /// </summary>
        public long HeaderBytes { get; private set; } = 0;

        /// <summary>
        /// Fragments, in playing order.
        /// </summary>
        public List<RecordingFragment> Fragments { get; } = new List<RecordingFragment>();

        /// <summary>
        /// Length of the video in seconds.
        /// </summary>
        public double DurationSeconds
        {
            get
            {
                return Fragments.Sum(f => f.DurationSeconds);
            }
        }

        #endregion

        #region Private-Members

        private const int _MaxIndexBytes = 1048576;

        #endregion

        #region Public-Methods

        /// <summary>
        /// Read the index of a recording.
        /// </summary>
        /// <param name="file">File.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Index, or null when the file is missing or has none.</returns>
        public static async Task<RecordingIndex?> ReadAsync(string file, CancellationToken token = default)
        {
            try
            {
                using (FileStream stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 4096, true))
                {
                    byte[] header = new byte[16];
                    long position = 0;
                    while (position + 8 <= stream.Length)
                    {
                        stream.Seek(position, SeekOrigin.Begin);
                        int read = await stream.ReadAtLeastAsync(header, header.Length, false, token).ConfigureAwait(false);
                        if (read < 8) return null;

                        long size = BinaryPrimitives.ReadUInt32BigEndian(header);
                        string type = Encoding.ASCII.GetString(header, 4, 4);
                        if (size == 1 && read >= 16) size = (long)BinaryPrimitives.ReadUInt64BigEndian(header.AsSpan(8));
                        if (size < 8 || type == "moof" || type == "mdat") return null;
                        if (type == "sidx") return size > _MaxIndexBytes ? null : await ReadIndexAsync(stream, position, (int)size, token).ConfigureAwait(false);
                        position += size;
                    }
                }
            }
            catch (FileNotFoundException)
            {
                // Removed while it was being read.
            }
            catch (DirectoryNotFoundException)
            {
                // Removed while it was being read.
            }

            return null;
        }

        /// <summary>
        /// Start of the fragment that holds a moment.
        /// </summary>
        /// <param name="seconds">Seconds from the beginning of the recording.</param>
        /// <returns>Seconds from the beginning of the recording.</returns>
        public double KeyFrameBefore(double seconds)
        {
            RecordingFragment? fragment = Fragments.LastOrDefault(f => f.StartSeconds <= seconds);
            return fragment == null ? 0 : fragment.StartSeconds;
        }

        #endregion

        #region Private-Methods

        private static async Task<RecordingIndex?> ReadIndexAsync(FileStream stream, long position, int size, CancellationToken token)
        {
            byte[] box = new byte[size];
            stream.Seek(position, SeekOrigin.Begin);
            if (await stream.ReadAtLeastAsync(box, size, false, token).ConfigureAwait(false) < size || size < 32) return null;

            bool wide = box[8] != 0;
            uint timescale = BinaryPrimitives.ReadUInt32BigEndian(box.AsSpan(16));
            int cursor = wide ? 36 : 28;
            long firstOffset = wide ? (long)BinaryPrimitives.ReadUInt64BigEndian(box.AsSpan(28)) : BinaryPrimitives.ReadUInt32BigEndian(box.AsSpan(24));
            if (timescale < 1 || cursor + 4 > size) return null;
            int count = BinaryPrimitives.ReadUInt16BigEndian(box.AsSpan(cursor + 2));
            cursor += 4;
            if (cursor + (count * 12L) > size) return null;

            RecordingIndex index = new RecordingIndex { HeaderBytes = position };
            long offset = position + size + firstOffset;
            double start = 0;
            for (int i = 0; i < count; i++)
            {
                long bytes = BinaryPrimitives.ReadUInt32BigEndian(box.AsSpan(cursor)) & 0x7FFFFFFF;
                double duration = BinaryPrimitives.ReadUInt32BigEndian(box.AsSpan(cursor + 4)) / (double)timescale;
                index.Fragments.Add(new RecordingFragment(offset, bytes, start, duration));
                offset += bytes;
                start += duration;
                cursor += 12;
            }

            return index.Fragments.Count < 1 ? null : index;
        }

        #endregion
    }
}

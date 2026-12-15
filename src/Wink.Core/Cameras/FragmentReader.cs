namespace Wink.Core.Cameras
{
    using System;
    using System.Buffers.Binary;
    using System.Text;

    /// <summary>
    /// Reads how long the parts of a fragmented MP4 file are. The index that finished recordings have does not exist while a
    /// file is being written.
    /// </summary>
    internal class FragmentReader
    {
        #region Private-Members

        private readonly uint _TrackId = 0;
        private readonly uint _Timescale = 0;
        private readonly uint _DefaultDuration = 0;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate. H.265 video is marked in the header in the way that Apple devices and Safari need.
        /// </summary>
        /// <param name="header">The file up to the end of its moov box. Changed in place.</param>
        public FragmentReader(byte[] header)
        {
            if (header == null) throw new ArgumentNullException(nameof(header));
            int moov = Find(header, 0, header.Length, "moov", 0);
            if (moov < 0) return;
            int moovEnd = End(header, moov);

            for (int i = 0; ; i++)
            {
                int trak = Find(header, moov + 8, moovEnd, "trak", i);
                if (trak < 0) break;
                int trakEnd = End(header, trak);
                int tkhd = Find(header, trak + 8, trakEnd, "tkhd", 0);
                int mdia = Find(header, trak + 8, trakEnd, "mdia", 0);
                if (tkhd < 0 || mdia < 0) continue;
                int mdiaEnd = End(header, mdia);
                int hdlr = Find(header, mdia + 8, mdiaEnd, "hdlr", 0);
                int mdhd = Find(header, mdia + 8, mdiaEnd, "mdhd", 0);
                if (hdlr < 0 || mdhd < 0 || Encoding.ASCII.GetString(header, hdlr + 16, 4) != "vide") continue;

                _TrackId = Read(header, tkhd + (header[tkhd + 8] == 1 ? 28 : 20));
                _Timescale = Read(header, mdhd + (header[mdhd + 8] == 1 ? 28 : 20));
                MarkHevc(header, mdia, mdiaEnd);
                break;
            }

            int mvex = Find(header, moov + 8, moovEnd, "mvex", 0);
            if (mvex < 0) return;
            for (int i = 0; ; i++)
            {
                int trex = Find(header, mvex + 8, End(header, mvex), "trex", i);
                if (trex < 0) break;
                if (Read(header, trex + 12) == _TrackId) _DefaultDuration = Read(header, trex + 20);
            }
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Length of the video in a part.
        /// </summary>
        /// <param name="moof">The moof box of the part.</param>
        /// <returns>Seconds, or 0 when it has no video.</returns>
        public double DurationSeconds(byte[] moof)
        {
            if (moof == null) throw new ArgumentNullException(nameof(moof));
            if (_Timescale < 1) return 0;
            long total = 0;
            for (int i = 0; ; i++)
            {
                int traf = Find(moof, 8, moof.Length, "traf", i);
                if (traf < 0) break;
                int trafEnd = End(moof, traf);
                int tfhd = Find(moof, traf + 8, trafEnd, "tfhd", 0);
                if (tfhd < 0 || Read(moof, tfhd + 12) != _TrackId) continue;

                uint flags = Read(moof, tfhd + 8) & 0xFFFFFF;
                int cursor = tfhd + 16 + ((flags & 0x1) != 0 ? 8 : 0) + ((flags & 0x2) != 0 ? 4 : 0);
                uint duration = (flags & 0x8) != 0 ? Read(moof, cursor) : _DefaultDuration;
                for (int j = 0; ; j++)
                {
                    int trun = Find(moof, traf + 8, trafEnd, "trun", j);
                    if (trun < 0) break;
                    total += RunDuration(moof, trun, duration);
                }
            }

            return total / (double)_Timescale;
        }

        #endregion

        #region Private-Methods

        private static long RunDuration(byte[] box, int trun, uint defaultDuration)
        {
            uint flags = Read(box, trun + 8) & 0xFFFFFF;
            uint samples = Read(box, trun + 12);
            if ((flags & 0x100) == 0) return (long)samples * defaultDuration;

            int cursor = trun + 16 + ((flags & 0x1) != 0 ? 4 : 0) + ((flags & 0x4) != 0 ? 4 : 0);
            int step = 4 + ((flags & 0x200) != 0 ? 4 : 0) + ((flags & 0x400) != 0 ? 4 : 0) + ((flags & 0x800) != 0 ? 4 : 0);
            long total = 0;
            for (uint i = 0; i < samples; i++, cursor += step) total += Read(box, cursor);
            return total;
        }

        private static void MarkHevc(byte[] header, int mdia, int mdiaEnd)
        {
            int minf = Find(header, mdia + 8, mdiaEnd, "minf", 0);
            int stbl = minf < 0 ? -1 : Find(header, minf + 8, End(header, minf), "stbl", 0);
            int stsd = stbl < 0 ? -1 : Find(header, stbl + 8, End(header, stbl), "stsd", 0);

            // Finished recordings get the same mark. The box starts with a version and a count of 4 bytes each.
            int entry = stsd < 0 ? -1 : Find(header, stsd + 16, End(header, stsd), "hev1", 0);
            if (entry >= 0) header[entry + 5] = (byte)'v';
            if (entry >= 0) header[entry + 6] = (byte)'c';
        }

        private static int Find(byte[] data, int from, int to, string type, int skip)
        {
            int position = from;
            while (position + 8 <= to)
            {
                uint size = Read(data, position);
                if (size < 8 || size > to - position) return -1;
                if (Encoding.ASCII.GetString(data, position + 4, 4) == type && skip-- == 0) return position;
                position += (int)size;
            }

            return -1;
        }

        private static int End(byte[] data, int box)
        {
            return box + (int)Read(data, box);
        }

        private static uint Read(byte[] data, int position)
        {
            return BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(position));
        }

        #endregion
    }
}

namespace Wink.Core.Cameras
{
    using System;

    /// <summary>
    /// Finds motion by comparing small grayscale frames with a slowly updated background. A change in overall
    /// brightness, such as a cloud or an exposure adjustment, is removed before comparing. Only the parts of the picture
    /// in the motion area count, and the score is the share of those parts that changed.
    /// Thread safety: not safe for concurrent use. Create one per stream.
    /// </summary>
    public class MotionDetector
    {
        #region Public-Members

        /// <summary>
        /// Frame width the detector expects.
        /// </summary>
        public const int FrameWidth = 160;

        /// <summary>
        /// Frame height the detector expects.
        /// </summary>
        public const int FrameHeight = 90;

        /// <summary>
        /// Bytes in one frame.
        /// </summary>
        public const int FrameBytes = FrameWidth * FrameHeight;

        /// <summary>
        /// Columns of the motion area grid. A cell is 10 by 10 pixels of the frame.
        /// </summary>
        public const int ZoneColumns = 16;

        /// <summary>
        /// Rows of the motion area grid.
        /// </summary>
        public const int ZoneRows = 9;

        /// <summary>
        /// Cells of the motion area grid, and the length of a motion area text.
        /// </summary>
        public const int ZoneCells = ZoneColumns * ZoneRows;

        /// <summary>
        /// Seconds that motion must last before an event starts. Single changed frames, from compression, rain, insects, or
        /// a light that switches, are ignored.
        /// </summary>
        public const double SecondsToStart = 1.0;

        /// <summary>
        /// Share of the watched pixels that must change for a frame to count as motion, 0 to 1. 0.25 at sensitivity 1,
        /// 0.05 at 50, and 0.005 at 100.
        /// </summary>
        public double Threshold { get; }

        /// <summary>
        /// Brightness levels, 0 to 255, by which a pixel must differ from the background to count as changed. 22 from
        /// sensitivity 50 up, rising to 30 at sensitivity 1.
        /// </summary>
        public float PixelThreshold { get; }

        /// <summary>
        /// Number of pixels in the motion area.
        /// </summary>
        public int WatchedPixels
        {
            get
            {
                return _Watched.Length;
            }
        }

        #endregion

        #region Private-Members

        private const int _WarmupFrames = 4;
        private const float _LearningRate = 0.08f;

        private readonly float[] _Background = new float[FrameBytes];
        private readonly int[] _Watched;
        private readonly int[] _Histogram = new int[511];
        private int _Frames = 0;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="sensitivity">Sensitivity, clamped to 1 (least) through 100 (most).</param>
        /// <param name="zones">Motion area as stored on the camera (see <see cref="IsValidZones"/>), or null for the whole picture.
        /// Text that is not a valid area also watches the whole picture.</param>
        public MotionDetector(int sensitivity, string? zones = null)
        {
            int clamped = Math.Clamp(sensitivity, 1, 100);
            Threshold = clamped <= 50
                ? 0.25 * Math.Pow(0.05 / 0.25, (clamped - 1) / 49.0)
                : 0.05 * Math.Pow(0.005 / 0.05, (clamped - 50) / 50.0);
            PixelThreshold = clamped >= 50 ? 22f : 22f + (8f * (50 - clamped) / 49f);
            _Watched = WatchedIndexes(IsValidZones(zones) && zones!.IndexOf('1') >= 0 ? zones : null);
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// True when a text is a motion area: ZoneCells characters, '1' for a watched cell and '0' for an ignored one, row by
        /// row from the top left.
        /// </summary>
        /// <param name="zones">Text.</param>
        /// <returns>True when valid.</returns>
        public static bool IsValidZones(string? zones)
        {
            if (zones == null || zones.Length != ZoneCells) return false;
            foreach (char c in zones)
            {
                if (c != '0' && c != '1') return false;
            }

            return true;
        }

        /// <summary>
        /// Frames in a row that must count as motion before an event starts, so that motion lasts SecondsToStart.
        /// </summary>
        /// <param name="framesPerSecond">Frames compared per second, at least 1.</param>
        /// <returns>Frames, at least 2.</returns>
        public static int FramesToStart(int framesPerSecond)
        {
            return Math.Max(2, (int)Math.Ceiling(Math.Max(1, framesPerSecond) * SecondsToStart) + 1);
        }

        /// <summary>
        /// Compare a frame with the background and update the background.
        /// </summary>
        /// <param name="frame">Grayscale frame of FrameBytes bytes.</param>
        /// <returns>Share of the watched pixels that changed, 0 to 1. Always 0 for the first few frames.</returns>
        /// <exception cref="ArgumentException">Thrown when the frame has the wrong size.</exception>
        public double Score(ReadOnlySpan<byte> frame)
        {
            if (frame.Length != FrameBytes) throw new ArgumentException("A frame must have " + FrameBytes + " bytes.", nameof(frame));

            if (_Frames == 0)
            {
                for (int i = 0; i < FrameBytes; i++) _Background[i] = frame[i];
                _Frames++;
                return 0;
            }

            // The brightness shift is the median difference of the watched pixels. A light outside the area does not change
            // it, and unlike the mean, a large object that fills part of a small area does not shift it.
            Array.Clear(_Histogram);
            foreach (int i in _Watched) _Histogram[(int)MathF.Round(frame[i] - _Background[i]) + 255]++;
            int half = (_Watched.Length + 1) / 2;
            int seen = 0;
            int median = 0;
            for (int d = 0; d < _Histogram.Length; d++)
            {
                seen += _Histogram[d];
                if (seen >= half)
                {
                    median = d - 255;
                    break;
                }
            }

            int changed = 0;
            foreach (int i in _Watched)
            {
                if (Math.Abs(frame[i] - _Background[i] - median) > PixelThreshold) changed++;
            }

            for (int i = 0; i < FrameBytes; i++) _Background[i] += (frame[i] - _Background[i]) * _LearningRate;

            _Frames++;
            return _Frames <= _WarmupFrames ? 0 : changed / (double)_Watched.Length;
        }

        #endregion

        #region Private-Methods

        private static int[] WatchedIndexes(string? zones)
        {
            int cellWidth = FrameWidth / ZoneColumns;
            int cellHeight = FrameHeight / ZoneRows;
            int count = 0;
            for (int i = 0; i < FrameBytes; i++)
            {
                if (zones == null || zones[((i / FrameWidth) / cellHeight * ZoneColumns) + ((i % FrameWidth) / cellWidth)] == '1') count++;
            }

            int[] watched = new int[count];
            int next = 0;
            for (int i = 0; i < FrameBytes; i++)
            {
                if (zones == null || zones[((i / FrameWidth) / cellHeight * ZoneColumns) + ((i % FrameWidth) / cellWidth)] == '1') watched[next++] = i;
            }

            return watched;
        }

        #endregion
    }
}

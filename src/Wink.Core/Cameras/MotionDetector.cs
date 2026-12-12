namespace Wink.Core.Cameras
{
    using System;

    /// <summary>
    /// Finds motion by comparing small grayscale frames with a slowly updated background. A change in overall
    /// brightness, such as a cloud or an exposure adjustment, is removed before comparing.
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
        /// Share of the picture that must change for a frame to count as motion, 0 to 1.
        /// </summary>
        public double Threshold { get; }

        #endregion

        #region Private-Members

        private const int _WarmupFrames = 4;
        private const float _LearningRate = 0.08f;
        private const float _PixelThreshold = 22f;

        private readonly float[] _Background = new float[FrameBytes];
        private int _Frames = 0;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="sensitivity">Sensitivity, clamped to 1 (least) through 100 (most).</param>
        public MotionDetector(int sensitivity)
        {
            double position = (Math.Clamp(sensitivity, 1, 100) - 1) / 99.0;
            Threshold = 0.10 * Math.Pow(0.02, position);
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Compare a frame with the background and update the background.
        /// </summary>
        /// <param name="frame">Grayscale frame of FrameBytes bytes.</param>
        /// <returns>Share of the picture that changed, 0 to 1. Always 0 for the first few frames.</returns>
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

            double shift = 0;
            for (int i = 0; i < FrameBytes; i++) shift += frame[i] - _Background[i];
            float mean = (float)(shift / FrameBytes);

            int changed = 0;
            for (int i = 0; i < FrameBytes; i++)
            {
                float difference = frame[i] - _Background[i];
                if (Math.Abs(difference - mean) > _PixelThreshold) changed++;
                _Background[i] += difference * _LearningRate;
            }

            _Frames++;
            return _Frames <= _WarmupFrames ? 0 : changed / (double)FrameBytes;
        }

        #endregion
    }
}

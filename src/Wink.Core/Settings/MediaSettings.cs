namespace Wink.Core.Settings
{
    using System;

    /// <summary>
    /// Where media is stored and which tools process it.
    /// </summary>
    public class MediaSettings
    {
        #region Public-Members

        /// <summary>
        /// Directory for recordings, snapshots, and live view files.
        /// </summary>
        public string StorageDirectory
        {
            get
            {
                return _StorageDirectory;
            }
            set
            {
                if (String.IsNullOrWhiteSpace(value)) throw new ArgumentNullException(nameof(StorageDirectory));
                _StorageDirectory = value;
            }
        }

        /// <summary>
        /// Path to ffmpeg.
        /// </summary>
        public string FfmpegPath
        {
            get
            {
                return _FfmpegPath;
            }
            set
            {
                if (String.IsNullOrWhiteSpace(value)) throw new ArgumentNullException(nameof(FfmpegPath));
                _FfmpegPath = value;
            }
        }

        /// <summary>
        /// Path to ffprobe.
        /// </summary>
        public string FfprobePath
        {
            get
            {
                return _FfprobePath;
            }
            set
            {
                if (String.IsNullOrWhiteSpace(value)) throw new ArgumentNullException(nameof(FfprobePath));
                _FfprobePath = value;
            }
        }

        /// <summary>
        /// Milliseconds to wait when testing a stream or taking a snapshot, 1000 to 120000. Default 15000.
        /// </summary>
        public int ProbeTimeoutMs
        {
            get
            {
                return _ProbeTimeoutMs;
            }
            set
            {
                _ProbeTimeoutMs = Math.Clamp(value, 1000, 120000);
            }
        }

        #endregion

        #region Private-Members

        private string _StorageDirectory = "media";
        private string _FfmpegPath = "ffmpeg";
        private string _FfprobePath = "ffprobe";
        private int _ProbeTimeoutMs = 15000;

        #endregion
    }
}

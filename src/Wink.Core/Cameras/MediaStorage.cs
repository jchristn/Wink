namespace Wink.Core.Cameras
{
    using System;
    using System.ComponentModel;
    using System.Diagnostics;
    using System.Globalization;
    using System.IO;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Layout of the media directory. The database stores paths relative to the root, so the directory can be moved.
    /// </summary>
    public class MediaStorage
    {
        #region Public-Members

        /// <summary>
        /// Absolute root directory.
        /// </summary>
        public string Root { get; }

        /// <summary>
        /// Directory for live view files. Emptied at startup.
        /// </summary>
        public string LiveDirectory
        {
            get
            {
                return Path.Combine(Root, "live");
            }
        }

        /// <summary>
        /// Directory for raw recording files that somebody still plays after they were stored. Emptied at startup.
        /// </summary>
        public string KeptDirectory
        {
            get
            {
                return Path.Combine(Root, "kept");
            }
        }

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate and create the root directory.
        /// </summary>
        /// <param name="root">Root directory.</param>
        public MediaStorage(string root)
        {
            if (String.IsNullOrWhiteSpace(root)) throw new ArgumentNullException(nameof(root));
            Root = Path.GetFullPath(root);
            Directory.CreateDirectory(Root);
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Directory where a camera's current segment is written.
        /// </summary>
        /// <param name="cameraId">Camera identifier.</param>
        /// <returns>Absolute path.</returns>
        public string IncomingDirectory(string cameraId)
        {
            return Path.Combine(Root, "incoming", cameraId);
        }

        /// <summary>
        /// Relative path for a finished segment.
        /// </summary>
        /// <param name="cameraId">Camera identifier.</param>
        /// <param name="recordingId">Recording identifier.</param>
        /// <param name="startUtc">Start of the segment.</param>
        /// <returns>Relative path with forward slashes.</returns>
        public static string RecordingPath(string cameraId, string recordingId, DateTime startUtc)
        {
            return "recordings/" + cameraId + "/" + startUtc.ToString("yyyy'/'MM'/'dd'/'HHmmss", CultureInfo.InvariantCulture) + "-" + recordingId + ".mp4";
        }

        /// <summary>
        /// Relative path for an event snapshot.
        /// </summary>
        /// <param name="cameraId">Camera identifier.</param>
        /// <param name="eventId">Event identifier.</param>
        /// <returns>Relative path with forward slashes.</returns>
        public static string SnapshotPath(string cameraId, string eventId)
        {
            return "snapshots/" + cameraId + "/" + eventId + ".jpg";
        }

        /// <summary>
        /// Resolve a relative path.
        /// </summary>
        /// <param name="relativePath">Relative path.</param>
        /// <returns>Absolute path.</returns>
        /// <exception cref="InvalidOperationException">Thrown when the path leads outside the root.</exception>
        public string Resolve(string relativePath)
        {
            if (String.IsNullOrWhiteSpace(relativePath)) throw new ArgumentNullException(nameof(relativePath));
            string full = Path.GetFullPath(Path.Combine(Root, relativePath));
            if (!full.StartsWith(Root + Path.DirectorySeparatorChar, StringComparison.Ordinal)) throw new InvalidOperationException("The media path leads outside the storage directory.");
            return full;
        }

        /// <summary>
        /// Delete a file if it exists.
        /// </summary>
        /// <param name="relativePath">Relative path, or null.</param>
        public void DeleteFile(string? relativePath)
        {
            if (String.IsNullOrWhiteSpace(relativePath)) return;
            string full = Resolve(relativePath);
            if (File.Exists(full)) File.Delete(full);
        }

        /// <summary>
        /// Delete every recording and snapshot of a camera. Saved clips are kept.
        /// </summary>
        /// <param name="cameraId">Camera identifier.</param>
        public void DeleteAll(string cameraId)
        {
            if (String.IsNullOrWhiteSpace(cameraId)) throw new ArgumentNullException(nameof(cameraId));
            DeleteDirectory(Resolve("recordings/" + cameraId));
            DeleteDirectory(Resolve("snapshots/" + cameraId));
            DeleteDirectory(Resolve(LowRecordings.Folder + "/" + cameraId));
            DeleteDirectory(IncomingDirectory(cameraId));
        }

        /// <summary>
        /// Free space on the disk that holds the root directory.
        /// </summary>
        /// <returns>Bytes, or null when the platform cannot say.</returns>
        public long? FreeBytes()
        {
            try
            {
                return (OperatingSystem.IsLinux() ? FreeBytesFromDf() : null) ?? new DriveInfo(Root).AvailableFreeSpace;
            }
            catch (IOException)
            {
                return null;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        /// <summary>
        /// Read the output of df -Pk.
        /// </summary>
        /// <param name="output">Output.</param>
        /// <returns>Free bytes, or null when the output is not understood.</returns>
        public static long? ParseDf(string? output)
        {
            string[] lines = (output ?? String.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries);
            Match match = Regex.Match(lines.Length < 2 ? String.Empty : lines[lines.Length - 1], "\\s\\d+\\s+\\d+\\s+(\\d+)\\s+\\d+%\\s");
            long kilobytes;
            return match.Success && Int64.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out kilobytes) ? kilobytes * 1024 : null;
        }

        /// <summary>
        /// Delete a directory and its contents if it exists.
        /// </summary>
        /// <param name="path">Absolute path.</param>
        public static void DeleteDirectory(string path)
        {
            if (Directory.Exists(path)) Directory.Delete(path, true);
        }

        #endregion

        #region Private-Methods

        private long? FreeBytesFromDf()
        {
            // DriveInfo multiplies by the wrong block size on the shared folders of Docker Desktop, and reports 256 times too much.
            try
            {
                ProcessStartInfo start = new ProcessStartInfo("df") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
                start.ArgumentList.Add("-Pk");
                start.ArgumentList.Add(Root);
                using (Process? process = Process.Start(start))
                {
                    if (process == null) return null;
                    string output = process.StandardOutput.ReadToEnd();
                    process.WaitForExit();
                    return process.ExitCode == 0 ? ParseDf(output) : null;
                }
            }
            catch (Win32Exception)
            {
                return null;
            }
        }

        #endregion
    }
}

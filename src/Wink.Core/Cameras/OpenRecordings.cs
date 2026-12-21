namespace Wink.Core.Cameras
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading.Tasks;

    /// <summary>
    /// The recording files that are being written, so that video can be played before its file is finished. A player must
    /// find the same files under the same names as long as it plays, so a file that somebody watches stays for a while after
    /// its finished recording was stored.
    /// Thread safety: safe for concurrent use.
    /// </summary>
    public class OpenRecordings
    {
        #region Public-Members

        /// <summary>
        /// How long a file stays after a viewer last asked for it.
        /// </summary>
        public static readonly TimeSpan KeepTime = TimeSpan.FromMinutes(15);

        #endregion

        #region Private-Members

        private readonly MediaStorage _Storage;
        private readonly ConcurrentDictionary<string, OpenRecording> _Files = new ConcurrentDictionary<string, OpenRecording>(StringComparer.Ordinal);

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate, and delete the files that viewers of an earlier run left.
        /// </summary>
        /// <param name="storage">File storage.</param>
        public OpenRecordings(MediaStorage storage)
        {
            _Storage = storage ?? throw new ArgumentNullException(nameof(storage));
            MediaStorage.DeleteDirectory(_Storage.KeptDirectory);
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Add a file that ffmpeg is about to write.
        /// </summary>
        /// <param name="cameraId">Camera identifier.</param>
        /// <param name="file">Full path.</param>
        /// <param name="startUtc">When its video starts, or null when that is not known yet.</param>
        public void Add(string cameraId, string file, DateTime? startUtc)
        {
            OpenRecording open = new OpenRecording(cameraId, file, startUtc);
            _Files[open.Id] = open;
        }

        /// <summary>
        /// Find a file by its path.
        /// </summary>
        /// <param name="file">Full path.</param>
        /// <returns>File, or null.</returns>
        public OpenRecording? FindFile(string file)
        {
            return _Files.Values.FirstOrDefault(o => String.Equals(o.FilePath, file, StringComparison.Ordinal));
        }

        /// <summary>
        /// Find a file by its identifier.
        /// </summary>
        /// <param name="id">Identifier.</param>
        /// <returns>File, or null.</returns>
        public OpenRecording? Find(string id)
        {
            OpenRecording? open;
            return _Files.TryGetValue(id, out open) ? open : null;
        }

        /// <summary>
        /// List the files of a camera.
        /// </summary>
        /// <param name="cameraId">Camera identifier.</param>
        /// <returns>Files, in no particular order.</returns>
        public List<OpenRecording> OfCamera(string cameraId)
        {
            return _Files.Values.Where(o => o.CameraId == cameraId).ToList();
        }

        /// <summary>
        /// Remove a raw file whose finished recording is stored. While somebody plays it, it is set aside instead.
        /// </summary>
        /// <param name="file">Full path.</param>
        /// <returns>Task.</returns>
        public async Task FinishAsync(string file)
        {
            OpenRecording? open = FindFile(file);
            if (open == null || open.TryRetire())
            {
                if (open != null) _Files.TryRemove(open.Id, out _);
                File.Delete(file);
                return;
            }

            Directory.CreateDirectory(_Storage.KeptDirectory);
            await open.KeepAsync(Path.Combine(_Storage.KeptDirectory, open.Id + ".mp4")).ConfigureAwait(false);
        }

        /// <summary>
        /// Forget the files of a camera that were announced but never written.
        /// </summary>
        /// <param name="cameraId">Camera identifier.</param>
        public void RemoveMissing(string cameraId)
        {
            foreach (OpenRecording open in OfCamera(cameraId).Where(o => !File.Exists(o.FilePath))) _Files.TryRemove(open.Id, out _);
        }

        /// <summary>
        /// Delete the kept file of a recording that somebody deleted.
        /// </summary>
        /// <param name="recordingId">Recording identifier.</param>
        public void Forget(string recordingId)
        {
            foreach (OpenRecording open in _Files.Values.Where(o => o.Kept && o.RecordingId == recordingId).ToList()) Remove(open);
        }

        /// <summary>
        /// Delete the kept files of a camera, and forget its other files.
        /// </summary>
        /// <param name="cameraId">Camera identifier.</param>
        public void ForgetCamera(string cameraId)
        {
            foreach (OpenRecording open in OfCamera(cameraId).Concat(OfCamera(LowRecordings.OpenKey(cameraId)))) Remove(open);
        }

        /// <summary>
        /// Delete the kept files that nobody asked for lately.
        /// </summary>
        public void Sweep()
        {
            DateTime cutoff = DateTime.UtcNow - KeepTime;
            foreach (OpenRecording open in _Files.Values.Where(o => o.Kept && o.LastUsedUtc < cutoff).ToList()) Remove(open);
        }

        #endregion

        #region Private-Methods

        private void Remove(OpenRecording open)
        {
            open.Retire();
            if (open.Kept && File.Exists(open.FilePath)) File.Delete(open.FilePath);
            _Files.TryRemove(open.Id, out _);
        }

        #endregion
    }
}

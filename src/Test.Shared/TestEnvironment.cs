namespace Test.Shared
{
    using System;
    using System.ComponentModel;
    using System.Diagnostics;
    using System.IO;
    using System.Threading;
    using Wink.Core.Settings;

    /// <summary>
    /// Shared test environment: a temporary directory, test settings, and ffmpeg detection.
    /// </summary>
    public static class TestEnvironment
    {
        #region Public-Members

        /// <summary>
        /// Skip reason for cases that need ffmpeg, or null when ffmpeg is available.
        /// </summary>
        public static string? FfmpegSkipReason
        {
            get
            {
                return _FfmpegAvailable.Value ? null : "ffmpeg and ffprobe are not on the PATH.";
            }
        }

        /// <summary>
        /// Root directory for test files. Removed when the process exits.
        /// </summary>
        public static string Root
        {
            get
            {
                return _Root.Value;
            }
        }

        #endregion

        #region Private-Members

        private static readonly Lazy<bool> _FfmpegAvailable = new Lazy<bool>(() => Runs("ffmpeg") && Runs("ffprobe"), LazyThreadSafetyMode.ExecutionAndPublication);
        private static readonly Lazy<string> _Root = new Lazy<string>(CreateRoot, LazyThreadSafetyMode.ExecutionAndPublication);

        #endregion

        #region Public-Methods

        /// <summary>
        /// Settings for tests: everything under the test root, and nothing that reaches the network.
        /// </summary>
        /// <returns>Settings.</returns>
        public static WinkSettings CreateSettings()
        {
            string directory = Path.Combine(Root, "server-" + Guid.NewGuid().ToString("N"));
            WinkSettings settings = new WinkSettings();
            settings.Database.Filename = Path.Combine(directory, "wink.db");
            settings.Media.StorageDirectory = Path.Combine(directory, "media");
            settings.Recording.MinimumFreeGigabytes = 0;
            settings.Discovery.Enable = false;
            settings.Logging.ConsoleLogging = false;
            settings.Logging.LogDirectory = null;
            settings.Telemetry.Enable = false;
            return settings;
        }

        #endregion

        #region Private-Methods

        private static string CreateRoot()
        {
            string root = Path.Combine(Path.GetTempPath(), "wink-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            AppDomain.CurrentDomain.ProcessExit += (sender, args) =>
            {
                try
                {
                    Directory.Delete(root, true);
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            };
            return root;
        }

        private static bool Runs(string program)
        {
            try
            {
                using (Process? process = Process.Start(new ProcessStartInfo(program, "-version") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false }))
                {
                    if (process == null) return false;
                    process.StandardOutput.ReadToEnd();
                    process.WaitForExit();
                    return process.ExitCode == 0;
                }
            }
            catch (Win32Exception)
            {
                return false;
            }
        }

        #endregion
    }
}

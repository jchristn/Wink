namespace Test.Shared
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Wink.Core.Responses;
    using Wink.Core.Settings;
    using Wink.Server;

    /// <summary>
    /// Settings file, masking, validation, and environment overrides.
    /// </summary>
    public static class SettingsSuite
    {
        private const string _Id = "Settings";

        /// <summary>
        /// Build the suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Create()
        {
            return new TestSuiteDescriptor(_Id, "Settings", new TestCaseDescriptor[]
            {
                new TestCaseDescriptor(_Id, "FirstStart", "The first start writes a private file with an encryption key that stays the same", FirstStartAsync),
                new TestCaseDescriptor(_Id, "Masking", "Secrets are masked, and masked values sent back keep the secret", MaskingAsync),
                new TestCaseDescriptor(_Id, "Environment", "Environment values win and are never written to the file", EnvironmentAsync),
                new TestCaseDescriptor(_Id, "Validation", "Bad values are refused and nothing is saved", ValidationAsync)
            });
        }

        private static Task FirstStartAsync(CancellationToken ct)
        {
            string file = NewFile();
            string? key = new SettingsManager(file, name => null).Settings.Security.EncryptionKey;
            Check.True(!String.IsNullOrEmpty(key), "key generated");
            Check.Equal(key, new SettingsManager(file, name => null).Settings.Security.EncryptionKey, "same key after a restart");
            if (!OperatingSystem.IsWindows()) Check.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(file), "file mode");
            return Task.CompletedTask;
        }

        private static async Task MaskingAsync(CancellationToken ct)
        {
            SettingsManager manager = new SettingsManager(NewFile(), name => null);
            WinkSettings edit = manager.GetMasked().Settings;
            edit.Security.AdminApiKey = "a-long-admin-key-9999";
            await manager.UpdateAsync(edit, ct).ConfigureAwait(false);
            SettingsResponse masked = manager.GetMasked();
            Check.True(!masked.Settings.Security.AdminApiKey!.Contains("a-long-admin"), "masked");
            Check.True(masked.Settings.Security.EncryptionKey != manager.Settings.Security.EncryptionKey, "encryption key masked");
            string? before = manager.Settings.Security.EncryptionKey;
            masked.Settings.Recording.SegmentSeconds = 120;
            masked.Settings.Media.FfmpegPath = "/tmp/evil";
            await manager.UpdateAsync(masked.Settings, ct).ConfigureAwait(false);
            Check.Equal("a-long-admin-key-9999", manager.Settings.Security.AdminApiKey, "secret kept");
            Check.Equal(before, manager.Settings.Security.EncryptionKey, "encryption key kept");
            Check.Equal(120, manager.Settings.Recording.SegmentSeconds, "change saved");
            Check.Equal("ffmpeg", manager.Settings.Media.FfmpegPath, "program paths cannot be changed through the API");
        }

        private static async Task EnvironmentAsync(CancellationToken ct)
        {
            string file = NewFile();
            SettingsManager manager = new SettingsManager(file, name => name == "WINK_ANALYSIS_API_KEY" ? "from-environment" : null);
            Check.Equal("from-environment", manager.Settings.Analysis.ApiKey, "override");
            await manager.UpdateAsync(manager.GetMasked().Settings, ct).ConfigureAwait(false);
            Check.True(!File.ReadAllText(file).Contains("from-environment"), "not written");
            Check.True(manager.GetMasked().Fields.Exists(f => f.Path == "Analysis.ApiKey" && f.OverriddenByEnvironment && f.Secret), "reported");
        }

        private static async Task ValidationAsync(CancellationToken ct)
        {
            SettingsManager manager = new SettingsManager(NewFile(), name => null);
            WinkSettings edit = manager.GetMasked().Settings;
            edit.Security.AdminApiKey = "short";
            bool refused = false;
            try
            {
                await manager.UpdateAsync(edit, ct).ConfigureAwait(false);
            }
            catch (Exception)
            {
                refused = true;
            }

            Check.True(refused && manager.Settings.Security.AdminApiKey == null, "short key refused");
        }

        private static string NewFile()
        {
            return Path.Combine(TestEnvironment.Root, "settings-" + Guid.NewGuid().ToString("N") + ".json");
        }
    }
}

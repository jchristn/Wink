namespace Test.Shared
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Wink.Core.Responses;
    using Wink.Core.Serialization;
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
                new TestCaseDescriptor(_Id, "OlderFile", "Settings that an older file lacks get their defaults and are written to it", OlderFileAsync),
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

        private static Task OlderFileAsync(CancellationToken ct)
        {
            string file = NewFile();
            string key = new SettingsManager(file, name => null).Settings.Security.EncryptionKey!;
            File.WriteAllText(file, "{ \"Security\": { \"EncryptionKey\": \"" + key + "\" }, \"Recording\": { \"RetentionHours\": 48 } }");
            SettingsManager manager = new SettingsManager(file, name => name == "WINK_DATABASE_PASSWORD" ? "from-environment" : null);
            Check.Equal(48, manager.Settings.Recording.RetentionHours, "value from the file");
            Check.Equal(30, manager.Settings.Recording.MotionPaddingSeconds, "default of a missing value");
            Check.True(manager.LoadWarning == null, "no warning");

            string written = File.ReadAllText(file);
            WinkSettings stored = WinkSerializer.Deserialize<WinkSettings>(written)!;
            Check.True(written.Contains("\"MotionPaddingSeconds\": 30") && written.Contains("\"Notifications\""), "missing values written");
            Check.True(stored.Recording.RetentionHours == 48 && stored.Security.EncryptionKey == key, "existing values kept");
            Check.True(!written.Contains("from-environment"), "environment values not written");
            if (!OperatingSystem.IsWindows()) Check.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(file), "file mode");

            new SettingsManager(file, name => null);
            Check.Equal(written, File.ReadAllText(file), "a complete file does not change");
            return Task.CompletedTask;
        }

        private static async Task MaskingAsync(CancellationToken ct)
        {
            SettingsManager manager = new SettingsManager(NewFile(), name => null);
            WinkSettings edit = manager.GetMasked().Settings;
            edit.Database.Password = "a-long-secret-9999";
            await manager.UpdateAsync(edit, ct).ConfigureAwait(false);
            SettingsResponse masked = manager.GetMasked();
            Check.True(!masked.Settings.Database.Password!.Contains("a-long"), "masked");
            Check.True(masked.Settings.Security.EncryptionKey != manager.Settings.Security.EncryptionKey, "encryption key masked");
            string? before = manager.Settings.Security.EncryptionKey;
            masked.Settings.Recording.SegmentSeconds = 120;
            masked.Settings.Media.FfmpegPath = "/tmp/evil";
            await manager.UpdateAsync(masked.Settings, ct).ConfigureAwait(false);
            Check.Equal("a-long-secret-9999", manager.Settings.Database.Password, "secret kept");
            Check.Equal(before, manager.Settings.Security.EncryptionKey, "encryption key kept");
            Check.Equal(120, manager.Settings.Recording.SegmentSeconds, "change saved");
            Check.Equal("ffmpeg", manager.Settings.Media.FfmpegPath, "program paths cannot be changed through the API");
        }

        private static async Task EnvironmentAsync(CancellationToken ct)
        {
            string file = NewFile();
            SettingsManager manager = new SettingsManager(file, name => name == "WINK_DATABASE_PASSWORD" ? "from-environment" : name == "WINK_DISCOVERY_SUBNETS" ? "10.1.2.0/24" : null);
            Check.Equal("from-environment", manager.Settings.Database.Password, "override");
            await manager.UpdateAsync(manager.GetMasked().Settings, ct).ConfigureAwait(false);
            Check.True(!File.ReadAllText(file).Contains("from-environment") && !File.ReadAllText(file).Contains("10.1.2.0"), "not written");
            Check.Equal("10.1.2.0/24", String.Join(",", manager.Settings.Discovery.Subnets), "network from the environment");
            Check.True(manager.GetMasked().Fields.Exists(f => f.Path == "Database.Password" && f.OverriddenByEnvironment && f.Secret), "reported");
        }

        private static async Task ValidationAsync(CancellationToken ct)
        {
            SettingsManager manager = new SettingsManager(NewFile(), name => null);
            WinkSettings edit = manager.GetMasked().Settings;
            edit.Discovery.Subnets.Add("everything");
            bool refused = false;
            try
            {
                await manager.UpdateAsync(edit, ct).ConfigureAwait(false);
            }
            catch (Exception)
            {
                refused = true;
            }

            Check.True(refused && manager.Settings.Discovery.Subnets.Count < 1, "bad network refused");
        }

        private static string NewFile()
        {
            return Path.Combine(TestEnvironment.Root, "settings-" + Guid.NewGuid().ToString("N") + ".json");
        }
    }
}

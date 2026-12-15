namespace Wink.Server
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Reflection;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Cameras;
    using Wink.Core.Cameras.Devices;
    using Wink.Core.Responses;
    using Wink.Core.Security;
    using Wink.Core.Serialization;
    using Wink.Core.Settings;

    /// <summary>
    /// Loads, overrides, masks, validates, and persists settings. The effective settings are the file settings with
    /// environment overrides applied; overrides are never written back to the file. After loading, the file is written back
    /// with every setting, so that settings added by a new version appear in it with their defaults.
    /// Thread safety: safe for concurrent use. Readers get an immutable snapshot reference.
    /// </summary>
    public class SettingsManager
    {
        #region Public-Members

        /// <summary>
        /// Environment variable naming the settings file.
        /// </summary>
        public const string SettingsFileVariable = "WINK_SETTINGS_FILE";

        /// <summary>
        /// Environment variable that overrides Security.EncryptionKey.
        /// </summary>
        public const string EncryptionKeyVariable = "WINK_ENCRYPTION_KEY";

        /// <summary>
        /// Environment variable that overrides Database.Password.
        /// </summary>
        public const string DatabasePasswordVariable = "WINK_DATABASE_PASSWORD";

        /// <summary>
        /// Environment variable that adds networks to Discovery.Subnets, separated with commas.
        /// </summary>
        public const string DiscoverySubnetsVariable = "WINK_DISCOVERY_SUBNETS";

        /// <summary>
        /// Environment variable that overrides Notifications.Relay.Url.
        /// </summary>
        public const string RelayUrlVariable = "WINK_RELAY_URL";

        /// <summary>
        /// Environment variable that overrides Notifications.Relay.AccessKey.
        /// </summary>
        public const string RelayAccessKeyVariable = "WINK_RELAY_ACCESS_KEY";

        /// <summary>
        /// Environment variable that overrides Notifications.Relay.SecretKey.
        /// </summary>
        public const string RelaySecretKeyVariable = "WINK_RELAY_SECRET_KEY";

        /// <summary>
        /// Prefix of masked secret values.
        /// </summary>
        public const string MaskPrefix = "****";

        /// <summary>
        /// Effective settings snapshot. Replace, never mutate, through <see cref="UpdateAsync"/>.
        /// </summary>
        public WinkSettings Settings
        {
            get
            {
                return Volatile.Read(ref _Effective);
            }
        }

        /// <summary>
        /// Settings file path.
        /// </summary>
        public string SettingsFile { get; }

        /// <summary>
        /// Whether a saved change needs a restart to take effect.
        /// </summary>
        public bool RestartRequired { get; private set; } = false;

        /// <summary>
        /// Why the file could not be written back after it was loaded, or null. The settings in use are not affected.
        /// </summary>
        public string? LoadWarning { get; private set; } = null;

        #endregion

        #region Private-Members

        private static readonly string[] _RestartSections = new string[] { "Rest", "Database", "Telemetry", "Logging" };
        private static readonly HashSet<string> _SecretPaths = new HashSet<string>(StringComparer.Ordinal)
        {
            "Security.EncryptionKey", "Database.Password", "Notifications.Relay.SecretKey"
        };

        // These decide which programs the server runs and whether stored passwords can be read, so the API cannot change them.
        private static readonly HashSet<string> _ReadOnlyPaths = new HashSet<string>(StringComparer.Ordinal)
        {
            "Security.EncryptionKey", "Media.FfmpegPath", "Media.FfprobePath", "Notifications.Relay.AccessKey"
        };

        private static readonly Dictionary<string, string> _OverrideVariables = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "Security.EncryptionKey", EncryptionKeyVariable },
            { "Database.Password", DatabasePasswordVariable },
            { "Notifications.Relay.Url", RelayUrlVariable },
            { "Notifications.Relay.AccessKey", RelayAccessKeyVariable },
            { "Notifications.Relay.SecretKey", RelaySecretKeyVariable }
        };

        private readonly Func<string, string?> _Environment;
        private readonly SemaphoreSlim _WriteLock = new SemaphoreSlim(1, 1);
        private WinkSettings _File;
        private WinkSettings _Effective;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Load settings from a file, creating it with defaults when missing.
        /// </summary>
        /// <param name="settingsFile">Settings file path.</param>
        /// <param name="environment">Environment lookup; defaults to process environment variables.</param>
        /// <exception cref="ArgumentNullException">Thrown when settingsFile is null or empty.</exception>
        /// <exception cref="InvalidDataException">Thrown when the file cannot be parsed.</exception>
        public SettingsManager(string settingsFile, Func<string, string?>? environment = null)
        {
            if (String.IsNullOrWhiteSpace(settingsFile)) throw new ArgumentNullException(nameof(settingsFile));
            SettingsFile = Path.GetFullPath(settingsFile);
            _Environment = environment ?? Environment.GetEnvironmentVariable;

            if (File.Exists(SettingsFile))
            {
                string json = File.ReadAllText(SettingsFile, Encoding.UTF8);
                WinkSettings? parsed;
                try
                {
                    parsed = WinkSerializer.Deserialize<WinkSettings>(json);
                }
                catch (Exception ex)
                {
                    throw new InvalidDataException("Settings file '" + SettingsFile + "' could not be parsed: " + ex.Message, ex);
                }

                _File = parsed ?? new WinkSettings();
                bool newKey = String.IsNullOrWhiteSpace(_File.Security.EncryptionKey) && Override("Security.EncryptionKey") == null;
                if (newKey) EnsureEncryptionKey(_File);

                // Settings that an older file lacks have their defaults now. Writing them back shows every setting in the file.
                string complete = WinkSerializer.Serialize(_File, true);
                if (!String.Equals(json, complete, StringComparison.Ordinal))
                {
                    try
                    {
                        ReplaceFile(complete);
                    }
                    catch (Exception ex) when (!newKey && (ex is IOException || ex is UnauthorizedAccessException))
                    {
                        // The settings in use are right without the file. Only a new encryption key must not be lost.
                        LoadWarning = "Settings file '" + SettingsFile + "' could not be updated with new settings: " + ex.Message;
                    }
                }
            }
            else
            {
                _File = new WinkSettings();
                string? directory = Path.GetDirectoryName(SettingsFile);
                if (!String.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                EnsureEncryptionKey(_File);
                WriteFile(SettingsFile, WinkSerializer.Serialize(_File, true));
            }

            _Effective = ApplyOverrides(Clone(_File));
        }

        /// <summary>
        /// Wrap in-memory settings without a file on disk. Used by tests; persistence writes to the given path.
        /// </summary>
        /// <param name="settings">Settings.</param>
        /// <param name="settingsFile">Path used when persisting.</param>
        /// <param name="environment">Environment lookup.</param>
        /// <exception cref="ArgumentNullException">Thrown when settings or settingsFile is null.</exception>
        public SettingsManager(WinkSettings settings, string settingsFile, Func<string, string?>? environment = null)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            if (String.IsNullOrWhiteSpace(settingsFile)) throw new ArgumentNullException(nameof(settingsFile));
            SettingsFile = Path.GetFullPath(settingsFile);
            _Environment = environment ?? (name => null);
            _File = Clone(settings);
            EnsureEncryptionKey(_File);
            _Effective = ApplyOverrides(Clone(_File));
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Settings with secrets masked, plus field metadata.
        /// </summary>
        /// <returns>Response.</returns>
        public SettingsResponse GetMasked()
        {
            WinkSettings masked = Clone(Settings);
            masked.Security.EncryptionKey = Mask(masked.Security.EncryptionKey);
            masked.Database.Password = Mask(masked.Database.Password);
            masked.Notifications.Relay.SecretKey = Mask(masked.Notifications.Relay.SecretKey);

            return new SettingsResponse
            {
                Settings = masked,
                Fields = BuildMetadata(),
                RestartRequired = RestartRequired,
                SettingsFile = SettingsFile
            };
        }

        /// <summary>
        /// Validate, merge masked secrets, persist, and apply new settings.
        /// </summary>
        /// <param name="incoming">Settings as edited by the caller; masked secrets keep their stored values.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The masked result.</returns>
        /// <exception cref="ArgumentNullException">Thrown when incoming is null.</exception>
        /// <exception cref="ArgumentException">Thrown when the settings are invalid.</exception>
        public async Task<SettingsResponse> UpdateAsync(WinkSettings incoming, CancellationToken token = default)
        {
            if (incoming == null) throw new ArgumentNullException(nameof(incoming));

            await _WriteLock.WaitAsync(token).ConfigureAwait(false);
            try
            {
                WinkSettings next = Clone(incoming);
                WinkSettings current = _File;
                WinkSettings effective = _Effective;

                next.Security.EncryptionKey = current.Security.EncryptionKey;
                next.Media.FfmpegPath = current.Media.FfmpegPath;
                next.Media.FfprobePath = current.Media.FfprobePath;
                next.Database.Password = Restore(next.Database.Password, current.Database.Password);
                next.Notifications.Relay.AccessKey = current.Notifications.Relay.AccessKey;
                next.Notifications.Relay.SecretKey = Restore(next.Notifications.Relay.SecretKey, current.Notifications.Relay.SecretKey);

                // Networks that come only from the environment stay out of the file.
                string[] fromEnvironment = EnvironmentSubnets();
                next.Discovery.Subnets.RemoveAll(s => fromEnvironment.Contains(s) && !current.Discovery.Subnets.Contains(s));

                List<string> errors = Validate(next);
                if (errors.Count > 0) throw new ArgumentException(String.Join(" ", errors));

                bool restart = false;
                foreach (string section in _RestartSections)
                {
                    if (!String.Equals(SectionJson(current, section), SectionJson(next, section), StringComparison.Ordinal)) restart = true;
                }

                if (!String.Equals(current.Media.StorageDirectory, next.Media.StorageDirectory, StringComparison.Ordinal)) restart = true;

                Save(next);
                if (restart) RestartRequired = true;
                return GetMasked();
            }
            finally
            {
                _WriteLock.Release();
            }
        }

        /// <summary>
        /// Store the credential this server got from the relay, or clear it. Registration is the only way to set the access key.
        /// </summary>
        /// <param name="accessKey">Access key, or null to clear it.</param>
        /// <param name="secretKey">Secret key, or null to clear it.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task SetRelayCredentialAsync(string? accessKey, string? secretKey, CancellationToken token = default)
        {
            await _WriteLock.WaitAsync(token).ConfigureAwait(false);
            try
            {
                WinkSettings next = Clone(_File);
                next.Notifications.Relay.AccessKey = String.IsNullOrWhiteSpace(accessKey) ? null : accessKey;
                next.Notifications.Relay.SecretKey = String.IsNullOrWhiteSpace(secretKey) ? null : secretKey;
                Save(next);
            }
            finally
            {
                _WriteLock.Release();
            }
        }

        /// <summary>
        /// Mask a secret as "****" plus its last four characters.
        /// </summary>
        /// <param name="value">Secret.</param>
        /// <returns>Masked value, or null when the secret is not set.</returns>
        public static string? Mask(string? value)
        {
            if (String.IsNullOrEmpty(value)) return null;
            if (value.Length <= 4) return MaskPrefix;
            return MaskPrefix + value.Substring(value.Length - 4);
        }

        /// <summary>
        /// Validate settings beyond what the setters enforce.
        /// </summary>
        /// <param name="settings">Settings.</param>
        /// <returns>Errors; empty when valid.</returns>
        public static List<string> Validate(WinkSettings settings)
        {
            List<string> errors = new List<string>();
            if (settings == null)
            {
                errors.Add("Settings are required.");
                return errors;
            }

            foreach (string? secret in new string?[] { settings.Database.Password, settings.Notifications.Relay.SecretKey })
            {
                if (secret != null && secret.StartsWith(MaskPrefix, StringComparison.Ordinal)) errors.Add("A secret must not start with '" + MaskPrefix + "'.");
            }

            foreach (string subnet in settings.Discovery.Subnets)
            {
                if (NetworkRange.TryParse(subnet) == null) errors.Add("Discovery.Subnets: '" + subnet + "' is not a network such as 192.168.1.0/24.");
            }

            if (settings.Cameras.TimeZone != null && PosixTimeZone.Find(settings.Cameras.TimeZone) == null) errors.Add("Cameras.TimeZone: '" + settings.Cameras.TimeZone + "' is not a time zone such as America/Los_Angeles.");
            if (!IsRelayUrl(settings.Notifications.Relay.Url)) errors.Add("Notifications.Relay.Url: '" + settings.Notifications.Relay.Url + "' must be an https address, such as " + NotificationRelaySettings.DefaultUrl + ".");
            if (settings.Notifications.PublicUrl != null && !IsWebUrl(settings.Notifications.PublicUrl)) errors.Add("Notifications.PublicUrl: '" + settings.Notifications.PublicUrl + "' must be an http or https address, such as https://wink.example.com.");
            return errors;
        }

        #endregion

        #region Private-Methods

        private WinkSettings ApplyOverrides(WinkSettings settings)
        {
            settings.Security.EncryptionKey = Override("Security.EncryptionKey") ?? settings.Security.EncryptionKey;
            settings.Database.Password = Override("Database.Password") ?? settings.Database.Password;
            settings.Notifications.Relay.Url = Override("Notifications.Relay.Url") ?? settings.Notifications.Relay.Url;
            settings.Notifications.Relay.AccessKey = Override("Notifications.Relay.AccessKey") ?? settings.Notifications.Relay.AccessKey;
            settings.Notifications.Relay.SecretKey = Override("Notifications.Relay.SecretKey") ?? settings.Notifications.Relay.SecretKey;
            foreach (string subnet in EnvironmentSubnets())
            {
                if (NetworkRange.TryParse(subnet) != null && !settings.Discovery.Subnets.Contains(subnet)) settings.Discovery.Subnets.Add(subnet);
            }

            return settings;
        }

        private void Save(WinkSettings next)
        {
            ReplaceFile(WinkSerializer.Serialize(next, true));

            _File = next;
            Volatile.Write(ref _Effective, ApplyOverrides(Clone(next)));
        }

        private static bool IsWebUrl(string value)
        {
            Uri? uri;
            if (!Uri.TryCreate(value, UriKind.Absolute, out uri)) return false;
            return (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp) && String.IsNullOrEmpty(uri.UserInfo) && String.IsNullOrEmpty(uri.Query);
        }

        private static bool IsRelayUrl(string value)
        {
            if (!IsWebUrl(value)) return false;
            Uri uri = new Uri(value);
            // Plain http is only for a relay on this computer, which tests use.
            return uri.Scheme == Uri.UriSchemeHttps || uri.Host == "127.0.0.1";
        }

        private string? Override(string path)
        {
            string? value = _Environment(_OverrideVariables[path]);
            return String.IsNullOrWhiteSpace(value) ? null : value;
        }

        private static void EnsureEncryptionKey(WinkSettings settings)
        {
            if (String.IsNullOrWhiteSpace(settings.Security.EncryptionKey)) settings.Security.EncryptionKey = SecretProtector.GenerateKey();
        }

        private void ReplaceFile(string json)
        {
            string temp = SettingsFile + ".tmp";
            WriteFile(temp, json);
            try
            {
                File.Move(temp, SettingsFile, true);
            }
            catch (IOException)
            {
                // A bind-mounted single file (Docker) cannot be replaced by a rename; overwrite it in place.
                File.Copy(temp, SettingsFile, true);
                File.Delete(temp);
            }
        }

        private static void WriteFile(string path, string json)
        {
            // The file holds the encryption key, so only its owner may read it.
            FileStreamOptions options = new FileStreamOptions { Mode = FileMode.Create, Access = FileAccess.Write };
            if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            using (FileStream stream = new FileStream(path, options))
            {
                stream.Write(new UTF8Encoding(false).GetBytes(json));
            }
        }

        private string[] EnvironmentSubnets()
        {
            return (_Environment(DiscoverySubnetsVariable) ?? String.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        }

        private static string? Restore(string? incoming, string? stored)
        {
            if (incoming == null) return null;
            if (!incoming.StartsWith(MaskPrefix, StringComparison.Ordinal)) return incoming;

            // A value that comes only from the environment stays out of the file.
            return stored;
        }

        private List<SettingsFieldMetadata> BuildMetadata()
        {
            List<SettingsFieldMetadata> fields = new List<SettingsFieldMetadata>();
            Walk(typeof(WinkSettings), String.Empty, fields, 0);
            return fields;
        }

        private void Walk(Type type, string prefix, List<SettingsFieldMetadata> fields, int depth)
        {
            if (depth > 4) return;
            foreach (PropertyInfo property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.CanRead && p.CanWrite))
            {
                string path = prefix.Length == 0 ? property.Name : prefix + "." + property.Name;
                Type propertyType = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;

                if (IsLeaf(propertyType))
                {
                    fields.Add(Describe(path));
                    continue;
                }

                if (typeof(IEnumerable).IsAssignableFrom(propertyType) && propertyType.IsGenericType)
                {
                    Type element = propertyType.GetGenericArguments()[0];
                    if (IsLeaf(element)) fields.Add(Describe(path));
                    else Walk(element, path + "[]", fields, depth + 1);
                    continue;
                }

                Walk(propertyType, path, fields, depth + 1);
            }
        }

        private SettingsFieldMetadata Describe(string path)
        {
            string section = path.Split('.')[0];
            bool restart = _RestartSections.Contains(section, StringComparer.Ordinal) || path == "Media.StorageDirectory";
            SettingsFieldMetadata meta = new SettingsFieldMetadata
            {
                Path = path,
                ApplyMode = restart ? "Restart" : "Live",
                Secret = _SecretPaths.Contains(path),
                ReadOnly = _ReadOnlyPaths.Contains(path)
            };

            if (_OverrideVariables.ContainsKey(path) && Override(path) != null)
            {
                meta.OverriddenByEnvironment = true;
                meta.EnvironmentVariable = _OverrideVariables[path];
            }

            return meta;
        }

        private static bool IsLeaf(Type type)
        {
            return type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(decimal) || type == typeof(DateTime);
        }

        private static string SectionJson(WinkSettings settings, string section)
        {
            PropertyInfo? property = typeof(WinkSettings).GetProperty(section);
            if (property == null) return String.Empty;
            return WinkSerializer.Serialize(property.GetValue(settings), false);
        }

        private static WinkSettings Clone(WinkSettings settings)
        {
            return WinkSerializer.Deserialize<WinkSettings>(WinkSerializer.Serialize(settings, false)) ?? new WinkSettings();
        }

        #endregion
    }
}

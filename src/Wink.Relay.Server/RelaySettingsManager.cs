namespace Wink.Relay.Server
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
    using Wink.Relay.Core.Responses;
    using Wink.Relay.Core.Security;
    using Wink.Relay.Core.Serialization;
    using Wink.Relay.Core.Settings;

    /// <summary>
    /// Loads, overrides, masks, validates, and persists settings. The effective settings are the file settings with
    /// environment overrides applied; overrides are never written back to the file. After loading, the file is written back
    /// with every setting, so that settings added by a new version appear in it with their defaults.
    /// Thread safety: safe for concurrent use. Readers get an immutable snapshot reference.
    /// </summary>
    public class RelaySettingsManager
    {
        #region Public-Members

        /// <summary>
        /// Environment variable naming the settings file.
        /// </summary>
        public const string SettingsFileVariable = "WINK_RELAY_SETTINGS_FILE";

        /// <summary>
        /// Environment variable that overrides Security.EncryptionKey.
        /// </summary>
        public const string EncryptionKeyVariable = "WINK_RELAY_ENCRYPTION_KEY";

        /// <summary>
        /// Environment variable that overrides Security.AdminKey.
        /// </summary>
        public const string AdminKeyVariable = "WINK_RELAY_ADMIN_KEY";

        /// <summary>
        /// Environment variable that overrides Expo.AccessToken.
        /// </summary>
        public const string ExpoAccessTokenVariable = "WINK_RELAY_EXPO_ACCESS_TOKEN";

        /// <summary>
        /// Prefix of masked secret values.
        /// </summary>
        public const string MaskPrefix = "****";

        /// <summary>
        /// Effective settings snapshot. Replace, never mutate, through <see cref="UpdateAsync"/>.
        /// </summary>
        public RelaySettings Settings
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
            "Security.EncryptionKey", "Security.AdminKey", "Expo.AccessToken"
        };

        // These decide whether stored tokens can be read and who is the publisher, so the API cannot change them. They change in
        // .env or the file, followed by a restart.
        private static readonly HashSet<string> _ReadOnlyPaths = new HashSet<string>(StringComparer.Ordinal)
        {
            "Security.EncryptionKey", "Security.AdminKey"
        };

        private static readonly Dictionary<string, string> _OverrideVariables = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "Security.EncryptionKey", EncryptionKeyVariable },
            { "Security.AdminKey", AdminKeyVariable },
            { "Expo.AccessToken", ExpoAccessTokenVariable }
        };

        private readonly Func<string, string?> _Environment;
        private readonly SemaphoreSlim _WriteLock = new SemaphoreSlim(1, 1);
        private RelaySettings _File;
        private RelaySettings _Effective;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Load settings from a file, creating it with defaults when missing.
        /// </summary>
        /// <param name="settingsFile">Settings file path.</param>
        /// <param name="environment">Environment lookup; defaults to process environment variables.</param>
        /// <exception cref="ArgumentNullException">Thrown when settingsFile is null or empty.</exception>
        /// <exception cref="InvalidDataException">Thrown when the file cannot be parsed.</exception>
        public RelaySettingsManager(string settingsFile, Func<string, string?>? environment = null)
        {
            if (String.IsNullOrWhiteSpace(settingsFile)) throw new ArgumentNullException(nameof(settingsFile));
            SettingsFile = Path.GetFullPath(settingsFile);
            _Environment = environment ?? Environment.GetEnvironmentVariable;

            if (File.Exists(SettingsFile))
            {
                string json = File.ReadAllText(SettingsFile, Encoding.UTF8);
                RelaySettings? parsed;
                try
                {
                    parsed = RelaySerializer.Deserialize<RelaySettings>(json);
                }
                catch (Exception ex)
                {
                    throw new InvalidDataException("Settings file '" + SettingsFile + "' could not be parsed: " + ex.Message, ex);
                }

                _File = parsed ?? new RelaySettings();
                bool newKey = String.IsNullOrWhiteSpace(_File.Security.EncryptionKey) && Override("Security.EncryptionKey") == null;
                if (newKey) EnsureEncryptionKey(_File);

                // Settings that an older file lacks have their defaults now. Writing them back shows every setting in the file.
                string complete = RelaySerializer.Serialize(_File, true);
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
                _File = new RelaySettings();
                string? directory = Path.GetDirectoryName(SettingsFile);
                if (!String.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                EnsureEncryptionKey(_File);
                WriteFile(SettingsFile, RelaySerializer.Serialize(_File, true));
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
        public RelaySettingsManager(RelaySettings settings, string settingsFile, Func<string, string?>? environment = null)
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
        public RelaySettingsResponse GetMasked()
        {
            RelaySettings masked = Clone(Settings);
            masked.Security.EncryptionKey = Mask(masked.Security.EncryptionKey);
            masked.Security.AdminKey = Mask(masked.Security.AdminKey);
            masked.Expo.AccessToken = Mask(masked.Expo.AccessToken);

            return new RelaySettingsResponse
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
        public async Task<RelaySettingsResponse> UpdateAsync(RelaySettings incoming, CancellationToken token = default)
        {
            if (incoming == null) throw new ArgumentNullException(nameof(incoming));

            await _WriteLock.WaitAsync(token).ConfigureAwait(false);
            try
            {
                RelaySettings next = Clone(incoming);
                RelaySettings current = _File;
                RelaySettings effective = _Effective;

                next.Security.EncryptionKey = current.Security.EncryptionKey;
                next.Security.AdminKey = current.Security.AdminKey;
                next.Expo.AccessToken = Restore(next.Expo.AccessToken, current.Expo.AccessToken);

                List<string> errors = Validate(next);
                if (errors.Count > 0) throw new ArgumentException(String.Join(" ", errors));

                bool restart = false;
                foreach (string section in _RestartSections)
                {
                    if (!String.Equals(SectionJson(current, section), SectionJson(next, section), StringComparison.Ordinal)) restart = true;
                }

                ReplaceFile(RelaySerializer.Serialize(next, true));

                _File = next;
                Volatile.Write(ref _Effective, ApplyOverrides(Clone(next)));
                if (restart) RestartRequired = true;
                return GetMasked();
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
        public static List<string> Validate(RelaySettings settings)
        {
            List<string> errors = new List<string>();
            if (settings == null)
            {
                errors.Add("Settings are required.");
                return errors;
            }

            foreach (string? secret in new string?[] { settings.Expo.AccessToken })
            {
                if (secret != null && secret.StartsWith(MaskPrefix, StringComparison.Ordinal)) errors.Add("A secret must not start with '" + MaskPrefix + "'.");
            }

            if (settings.Rest.TrustForwardedHeaders && settings.Rest.TrustedProxies.Count < 1) errors.Add("Rest.TrustedProxies must name the proxy when Rest.TrustForwardedHeaders is on.");
            return errors;
        }

        #endregion

        #region Private-Methods

        private RelaySettings ApplyOverrides(RelaySettings settings)
        {
            settings.Security.EncryptionKey = Override("Security.EncryptionKey") ?? settings.Security.EncryptionKey;
            settings.Security.AdminKey = Override("Security.AdminKey") ?? settings.Security.AdminKey;
            settings.Expo.AccessToken = Override("Expo.AccessToken") ?? settings.Expo.AccessToken;
            return settings;
        }

        private string? Override(string path)
        {
            string? value = _Environment(_OverrideVariables[path]);
            return String.IsNullOrWhiteSpace(value) ? null : value;
        }

        private static void EnsureEncryptionKey(RelaySettings settings)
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
            // The file can hold the encryption key, so only its owner may read it.
            FileStreamOptions options = new FileStreamOptions { Mode = FileMode.Create, Access = FileAccess.Write };
            if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            using (FileStream stream = new FileStream(path, options))
            {
                stream.Write(new UTF8Encoding(false).GetBytes(json));
            }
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
            Walk(typeof(RelaySettings), String.Empty, fields, 0);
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
            bool restart = _RestartSections.Contains(section, StringComparer.Ordinal);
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

        private static string SectionJson(RelaySettings settings, string section)
        {
            PropertyInfo? property = typeof(RelaySettings).GetProperty(section);
            if (property == null) return String.Empty;
            return RelaySerializer.Serialize(property.GetValue(settings), false);
        }

        private static RelaySettings Clone(RelaySettings settings)
        {
            return RelaySerializer.Deserialize<RelaySettings>(RelaySerializer.Serialize(settings, false)) ?? new RelaySettings();
        }

        #endregion
    }
}

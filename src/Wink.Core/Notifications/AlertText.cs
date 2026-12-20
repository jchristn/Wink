namespace Wink.Core.Notifications
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Reflection;
    using System.Text.Json;
    using Wink.Core.Enums;

    /// <summary>
    /// The title and body of an alert, in the language of the phone. Strings come from Notifications/Strings/{locale}.json,
    /// built into the assembly. An unknown language falls back to English, and a regional language such as pt-BR falls
    /// back to its base language.
    /// Thread safety: safe for concurrent use. The strings are read once.
    /// </summary>
    public static class AlertText
    {
        #region Public-Members

        /// <summary>
        /// Language used when none is given or the one given is not known.
        /// </summary>
        public const string DefaultLocale = "en";

        /// <summary>
        /// Languages with alert text.
        /// </summary>
        public static IReadOnlyList<string> Locales
        {
            get
            {
                return _Locales;
            }
        }

        #endregion

        #region Private-Members

        private const string _CameraToken = "{camera}";
        private static readonly string[] _Locales = new string[] { "en", "de", "es", "fr", "it", "pt", "ru", "ja", "zh", "ar", "hi", "ms" };
        private static readonly Dictionary<string, Dictionary<string, string>> _Strings = Load();

        #endregion

        #region Public-Methods

        /// <summary>
        /// The language whose strings are used for a locale.
        /// </summary>
        /// <param name="locale">Locale such as en, pt-BR, or zh_Hans_CN. Null for the default.</param>
        /// <returns>One of <see cref="Locales"/>.</returns>
        public static string Resolve(string? locale)
        {
            if (String.IsNullOrWhiteSpace(locale)) return DefaultLocale;
            string normalized = locale.Trim().Replace('_', '-').ToLowerInvariant();
            if (_Strings.ContainsKey(normalized)) return normalized;
            int dash = normalized.IndexOf('-');
            string language = dash > 0 ? normalized.Substring(0, dash) : normalized;
            return _Strings.ContainsKey(language) ? language : DefaultLocale;
        }

        /// <summary>
        /// The title of an alert: the camera name, or "Wink" when names are left out and for test alerts.
        /// </summary>
        /// <param name="locale">Locale of the phone, or null.</param>
        /// <param name="eventType">What the alert is about.</param>
        /// <param name="cameraName">Camera name, or null.</param>
        /// <param name="includeCameraNames">False to leave the camera name out.</param>
        /// <returns>Title.</returns>
        public static string Title(string? locale, NotificationEventTypeEnum eventType, string? cameraName, bool includeCameraNames)
        {
            if (eventType != NotificationEventTypeEnum.Test && includeCameraNames && !String.IsNullOrWhiteSpace(cameraName)) return cameraName.Trim();
            return Get(locale, "appName");
        }

        /// <summary>
        /// The body of an alert, a short sentence such as "Motion at Driveway" or "Motion detected".
        /// </summary>
        /// <param name="locale">Locale of the phone, or null.</param>
        /// <param name="eventType">What the alert is about.</param>
        /// <param name="cameraName">Camera name, or null.</param>
        /// <param name="includeCameraNames">False for the sentence without the camera name.</param>
        /// <returns>Body.</returns>
        public static string Body(string? locale, NotificationEventTypeEnum eventType, string? cameraName, bool includeCameraNames)
        {
            string key;
            switch (eventType)
            {
                case NotificationEventTypeEnum.Motion:
                    key = "motion";
                    break;
                case NotificationEventTypeEnum.CameraOffline:
                    key = "offline";
                    break;
                case NotificationEventTypeEnum.CameraOnline:
                    key = "online";
                    break;
                default:
                    return Get(locale, "test");
            }

            bool named = includeCameraNames && !String.IsNullOrWhiteSpace(cameraName);
            if (!named) return Get(locale, key + "Generic");
            return Get(locale, key).Replace(_CameraToken, cameraName!.Trim(), StringComparison.Ordinal);
        }

        /// <summary>
        /// The body of an alert sent to the Wink app. The same as <see cref="Body"/>, except that a test alert tells the
        /// person to tap it to open the app. ntfy and webhooks use <see cref="Body"/>, because they do not open the app.
        /// </summary>
        /// <param name="locale">Locale of the phone, or null.</param>
        /// <param name="eventType">What the alert is about.</param>
        /// <param name="cameraName">Camera name, or null.</param>
        /// <param name="includeCameraNames">False for the sentence without the camera name.</param>
        /// <returns>Body.</returns>
        public static string AppBody(string? locale, NotificationEventTypeEnum eventType, string? cameraName, bool includeCameraNames)
        {
            if (eventType == NotificationEventTypeEnum.Test) return Get(locale, "testApp");
            return Body(locale, eventType, cameraName, includeCameraNames);
        }

        /// <summary>
        /// One string, falling back to English when the language does not have it.
        /// </summary>
        /// <param name="locale">Locale, or null.</param>
        /// <param name="key">Key, such as motion or test.</param>
        /// <returns>Text.</returns>
        /// <exception cref="KeyNotFoundException">Thrown when English does not have the key either.</exception>
        public static string Get(string? locale, string key)
        {
            string? value;
            if (_Strings[Resolve(locale)].TryGetValue(key, out value) && !String.IsNullOrEmpty(value)) return value;
            if (_Strings[DefaultLocale].TryGetValue(key, out value) && !String.IsNullOrEmpty(value)) return value;
            throw new KeyNotFoundException("There is no alert text '" + key + "'.");
        }

        #endregion

        #region Private-Methods

        private static Dictionary<string, Dictionary<string, string>> Load()
        {
            Dictionary<string, Dictionary<string, string>> strings = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
            Assembly assembly = typeof(AlertText).Assembly;
            foreach (string locale in _Locales)
            {
                string name = "Wink.Core.Notifications.Strings." + locale + ".json";
                using (Stream? stream = assembly.GetManifestResourceStream(name))
                {
                    if (stream == null) throw new InvalidOperationException("The alert text resource '" + name + "' is missing from the build.");
                    Dictionary<string, string>? parsed = JsonSerializer.Deserialize<Dictionary<string, string>>(stream);
                    strings[locale] = parsed ?? new Dictionary<string, string>(StringComparer.Ordinal);
                }
            }

            return strings;
        }

        #endregion
    }
}

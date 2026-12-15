namespace Wink.Core.Notifications
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Database;
    using Wink.Core.Enums;
    using Wink.Core.Exceptions;
    using Wink.Core.Models;
    using Wink.Core.Requests;
    using Wink.Core.Security;

    /// <summary>
    /// Checks and applies changes to phones and alert channels: registration by push token, camera lists, quiet hours,
    /// and secrets that are encrypted and never returned.
    /// Thread safety: safe for concurrent use.
    /// </summary>
    public class NotificationEditor
    {
        #region Public-Members

        /// <summary>
        /// Most cameras in a camera list.
        /// </summary>
        public const int MaxCameras = 1000;

        #endregion

        #region Private-Members

        private static readonly Regex _ExpoToken = new Regex(@"^(ExponentPushToken|ExpoPushToken)\[[^\[\]\s]{1,480}\]$", RegexOptions.CultureInvariant);
        private static readonly Regex _Locale = new Regex(@"^[A-Za-z]{2,3}([-_][A-Za-z0-9]{1,8})*$", RegexOptions.CultureInvariant);
        private static readonly Regex _Topic = new Regex(@"^[A-Za-z0-9_-]{1,64}$", RegexOptions.CultureInvariant);

        private readonly DatabaseDriverBase _Database;
        private readonly SecretProtector _Protector;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="protector">Encrypts push tokens and channel secrets.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
        public NotificationEditor(DatabaseDriverBase database, SecretProtector protector)
        {
            _Database = database ?? throw new ArgumentNullException(nameof(database));
            _Protector = protector ?? throw new ArgumentNullException(nameof(protector));
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Register a phone for a user, or refresh it when its push token is already known. A phone registered by another
        /// user moves to this one. Choices such as cameras and quiet hours are kept.
        /// </summary>
        /// <param name="userId">Signed-in user.</param>
        /// <param name="request">Registration.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The phone.</returns>
        /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
        /// <exception cref="RequestValidationException">Thrown when a value is not valid.</exception>
        public async Task<NotificationDevice> RegisterAsync(string userId, NotificationDeviceRegisterRequest request, CancellationToken token = default)
        {
            if (String.IsNullOrWhiteSpace(userId)) throw new ArgumentNullException(nameof(userId));
            if (request == null) throw new ArgumentNullException(nameof(request));

            List<string> errors = new List<string>();
            string pushToken = (request.PushToken ?? String.Empty).Trim();
            if (!_ExpoToken.IsMatch(pushToken)) errors.Add("PushToken must be an Expo push token, such as ExponentPushToken[xxxx].");
            if (!Enum.IsDefined(typeof(NotificationPlatformEnum), request.Platform)) errors.Add("Platform must be Ios or Android.");
            string name = String.IsNullOrWhiteSpace(request.Name) ? "Phone" : request.Name.Trim();
            if (name.Length > 128) errors.Add("Name must be at most 128 characters.");
            string? appVersion = String.IsNullOrWhiteSpace(request.AppVersion) ? null : request.AppVersion.Trim();
            if (appVersion != null && appVersion.Length > 64) errors.Add("AppVersion must be at most 64 characters.");
            string? locale = CheckLocale(request.Locale, errors);
            if (errors.Count > 0) throw new RequestValidationException(errors);

            string hash = SecretHasher.HashKey(pushToken);
            NotificationDevice? device = await _Database.NotificationDevices.ReadByTokenHashAsync(hash, token).ConfigureAwait(false);
            bool created = device == null;
            if (device == null) device = new NotificationDevice { PushTokenHash = hash };

            device.UserId = userId;
            device.Name = name;
            device.Platform = request.Platform;
            device.PushTokenEncrypted = _Protector.Protect(NotificationService.PushTokenPurpose, pushToken);
            device.TokenLastFour = LastFour(pushToken.Substring(pushToken.IndexOf('[') + 1).TrimEnd(']'));
            device.AppVersion = appVersion;
            device.Locale = locale;
            device.Active = true;
            device.InactiveReason = null;

            if (created) await _Database.NotificationDevices.CreateAsync(device, token).ConfigureAwait(false);
            else await _Database.NotificationDevices.UpdateAsync(device, token).ConfigureAwait(false);
            return device;
        }

        /// <summary>
        /// Change a phone's name, cameras, switches, quiet hours, pause, and language.
        /// </summary>
        /// <param name="device">Stored phone; changed in place.</param>
        /// <param name="request">Changes.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The phone.</returns>
        /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
        /// <exception cref="RequestValidationException">Thrown when a value is not valid.</exception>
        public async Task<NotificationDevice> UpdateDeviceAsync(NotificationDevice device, NotificationDeviceUpdateRequest request, CancellationToken token = default)
        {
            if (device == null) throw new ArgumentNullException(nameof(device));
            if (request == null) throw new ArgumentNullException(nameof(request));

            List<string> errors = new List<string>();
            string name = CheckName(request.Name, errors);
            CheckQuietHours(request.QuietStartMinute, request.QuietEndMinute, errors);
            string? locale = request.LocaleProvided ? CheckLocale(request.Locale, errors) : device.Locale;
            List<string>? cameras = await CheckCamerasAsync(request.AllCameras, request.CameraIds, errors, token).ConfigureAwait(false);
            if (errors.Count > 0) throw new RequestValidationException(errors);

            device.Name = name;
            device.AllCameras = request.AllCameras;
            device.MotionAlerts = request.MotionAlerts;
            device.OfflineAlerts = request.OfflineAlerts;
            device.QuietStartMinute = request.QuietStartMinute;
            device.QuietEndMinute = request.QuietEndMinute;
            device.PausedUntilUtc = request.PausedUntilUtc == null ? null : Utc(request.PausedUntilUtc.Value);
            device.Locale = locale;
            await _Database.NotificationDevices.UpdateAsync(device, token).ConfigureAwait(false);
            if (cameras != null)
            {
                await _Database.NotificationDevices.SetCamerasAsync(device.Id, cameras, token).ConfigureAwait(false);
                device.CameraCount = cameras.Count;
            }

            return device;
        }

        /// <summary>
        /// Create an alert channel.
        /// </summary>
        /// <param name="request">Channel.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The channel.</returns>
        /// <exception cref="ArgumentNullException">Thrown when request is null.</exception>
        /// <exception cref="RequestValidationException">Thrown when a value is not valid.</exception>
        public async Task<NotificationChannel> CreateChannelAsync(NotificationChannelSaveRequest request, CancellationToken token = default)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            NotificationChannel channel = new NotificationChannel();
            List<string>? cameras = await ApplyAsync(channel, request, true, token).ConfigureAwait(false);
            await _Database.NotificationChannels.CreateAsync(channel, token).ConfigureAwait(false);
            if (cameras != null)
            {
                await _Database.NotificationChannels.SetCamerasAsync(channel.Id, cameras, token).ConfigureAwait(false);
                channel.CameraCount = cameras.Count;
            }

            return channel;
        }

        /// <summary>
        /// Change an alert channel. A secret that is left out is kept, null removes it, and text replaces it. The ntfy access
        /// token must be sent again when the server changes, so that it never goes to an address it was not meant for.
        /// </summary>
        /// <param name="channel">Stored channel; changed in place.</param>
        /// <param name="request">Changes.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The channel.</returns>
        /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
        /// <exception cref="RequestValidationException">Thrown when a value is not valid.</exception>
        public async Task<NotificationChannel> UpdateChannelAsync(NotificationChannel channel, NotificationChannelSaveRequest request, CancellationToken token = default)
        {
            if (channel == null) throw new ArgumentNullException(nameof(channel));
            if (request == null) throw new ArgumentNullException(nameof(request));
            List<string>? cameras = await ApplyAsync(channel, request, false, token).ConfigureAwait(false);
            await _Database.NotificationChannels.UpdateAsync(channel, token).ConfigureAwait(false);
            if (cameras != null)
            {
                await _Database.NotificationChannels.SetCamerasAsync(channel.Id, cameras, token).ConfigureAwait(false);
                channel.CameraCount = cameras.Count;
            }

            return channel;
        }

        #endregion

        #region Private-Methods

        private async Task<List<string>?> ApplyAsync(NotificationChannel channel, NotificationChannelSaveRequest request, bool creating, CancellationToken token)
        {
            List<string> errors = new List<string>();
            string name = CheckName(request.Name, errors);
            if (!Enum.IsDefined(typeof(NotificationChannelTypeEnum), request.Type)) errors.Add("Type must be Ntfy or Webhook.");
            string url = (request.Url ?? String.Empty).Trim();
            Uri? uri = CheckUrl(url, errors);
            string? topic = String.IsNullOrWhiteSpace(request.Topic) ? null : request.Topic.Trim();
            if (request.Type == NotificationChannelTypeEnum.Ntfy && (topic == null || !_Topic.IsMatch(topic))) errors.Add("Topic must be 1 to 64 letters, digits, hyphens, and underscores.");
            if (request.Type == NotificationChannelTypeEnum.Webhook) topic = null;

            string? secret = request.SecretProvided ? (String.IsNullOrEmpty(request.Secret) ? null : request.Secret) : null;
            if (secret != null && secret.Length > 1024) errors.Add("Secret must be at most 1024 characters.");
            if (secret != null && secret.Any(Char.IsWhiteSpace)) errors.Add("Secret must not contain spaces.");

            bool keepsSecret = !creating && !request.SecretProvided && channel.SecretEncrypted != null;
            if (keepsSecret && uri != null && channel.Type == NotificationChannelTypeEnum.Ntfy && !SameServer(channel.Url, uri))
                errors.Add("Send the access token again when the ntfy server changes.");
            if (keepsSecret && request.Type != channel.Type) errors.Add("Send the secret again when the type changes.");

            List<string>? cameras = await CheckCamerasAsync(request.AllCameras, request.CameraIds, errors, token).ConfigureAwait(false);
            if (errors.Count > 0) throw new RequestValidationException(errors);

            channel.Name = name;
            channel.Type = request.Type;
            channel.Url = url;
            channel.Topic = topic;
            if (request.SecretProvided)
            {
                channel.SecretEncrypted = secret == null ? null : _Protector.Protect(NotificationService.ChannelSecretPurpose, secret);
                channel.SecretLastFour = secret == null ? null : LastFour(secret);
            }

            channel.AllCameras = request.AllCameras;
            channel.MotionAlerts = request.MotionAlerts;
            channel.OfflineAlerts = request.OfflineAlerts;
            channel.AttachSnapshot = request.Type == NotificationChannelTypeEnum.Ntfy && request.AttachSnapshot;
            channel.Active = request.Active;
            return cameras;
        }

        private async Task<List<string>?> CheckCamerasAsync(bool allCameras, List<string>? cameraIds, List<string> errors, CancellationToken token)
        {
            // Without every camera and without a chosen camera, nothing could ever raise an alert.
            List<string> distinct = (cameraIds ?? new List<string>()).Where(c => !String.IsNullOrWhiteSpace(c)).Select(c => c.Trim()).Distinct(StringComparer.Ordinal).ToList();
            if (!allCameras && distinct.Count < 1)
            {
                errors.Add("Choose at least one camera in CameraIds, or set AllCameras to true.");
                return null;
            }

            if (cameraIds == null) return null;
            if (distinct.Count > MaxCameras)
            {
                errors.Add("CameraIds must have at most " + MaxCameras + " cameras.");
                return null;
            }

            foreach (string id in distinct)
            {
                if (await _Database.Cameras.ReadAsync(id, token).ConfigureAwait(false) == null) errors.Add("Camera '" + id + "' was not found.");
            }

            return distinct;
        }

        private static string CheckName(string? value, List<string> errors)
        {
            string name = (value ?? String.Empty).Trim();
            if (name.Length < 1) errors.Add("Name is required.");
            else if (name.Length > 128) errors.Add("Name must be at most 128 characters.");
            return name.Length < 1 ? "Unnamed" : name;
        }

        private static string? CheckLocale(string? value, List<string> errors)
        {
            if (String.IsNullOrWhiteSpace(value)) return null;
            string locale = value.Trim();
            if (locale.Length > 35 || !_Locale.IsMatch(locale)) errors.Add("Locale must be a language such as en, pt, or pt-BR.");
            return locale;
        }

        private static void CheckQuietHours(int? start, int? end, List<string> errors)
        {
            if ((start == null) != (end == null))
            {
                errors.Add("Set both QuietStartMinute and QuietEndMinute, or neither.");
                return;
            }

            if (start == null || end == null) return;
            if (start.Value < 0 || start.Value >= QuietHours.MinutesPerDay || end.Value < 0 || end.Value >= QuietHours.MinutesPerDay)
                errors.Add("QuietStartMinute and QuietEndMinute must be 0 to 1439.");
            else if (start.Value == end.Value) errors.Add("Quiet hours must start and end at different times.");
        }

        private static Uri? CheckUrl(string url, List<string> errors)
        {
            Uri? uri;
            if (url.Length < 1 || url.Length > 2048 || !Uri.TryCreate(url, UriKind.Absolute, out uri)
                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) || !String.IsNullOrEmpty(uri.UserInfo) || !String.IsNullOrEmpty(uri.Fragment))
            {
                errors.Add("Url must be an http or https address without a user name, such as https://ntfy.sh.");
                return null;
            }

            return uri;
        }

        private static bool SameServer(string stored, Uri next)
        {
            Uri? previous;
            if (!Uri.TryCreate(stored, UriKind.Absolute, out previous)) return false;
            return String.Equals(previous.Scheme, next.Scheme, StringComparison.OrdinalIgnoreCase)
                && String.Equals(previous.Host, next.Host, StringComparison.OrdinalIgnoreCase)
                && previous.Port == next.Port;
        }

        private static string? LastFour(string value)
        {
            // A value of four characters or fewer would be shown whole, so nothing is shown.
            if (String.IsNullOrEmpty(value) || value.Length <= 4) return null;
            return value.Substring(value.Length - 4);
        }

        private static DateTime Utc(DateTime value)
        {
            return value.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(value, DateTimeKind.Utc) : value.ToUniversalTime();
        }

        #endregion
    }
}

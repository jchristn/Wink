namespace Wink.Core.Requests
{
    using System;
    using Wink.Core.Enums;

    /// <summary>
    /// Sent by the app after sign-in and whenever the push token or the language changes.
    /// </summary>
    public class NotificationDeviceRegisterRequest
    {
        #region Public-Members

        /// <summary>
        /// An Expo push token, such as ExponentPushToken[xxxx]. At most 512 characters.
        /// </summary>
        public string PushToken { get; set; } = String.Empty;

        /// <summary>
        /// Kind of phone.
        /// </summary>
        public NotificationPlatformEnum Platform { get; set; } = NotificationPlatformEnum.Ios;

        /// <summary>
        /// Name of the phone, at most 128 characters.
        /// </summary>
        public string Name { get; set; } = String.Empty;

        /// <summary>
        /// Version of the app, at most 64 characters.
        /// </summary>
        public string? AppVersion { get; set; } = null;

        /// <summary>
        /// The app's language, such as en, pt, or pt-BR. Alerts are written in it.
        /// </summary>
        public string? Locale { get; set; } = null;

        #endregion
    }
}

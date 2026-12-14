namespace Wink.Relay.Sdk
{
    using System;

    /// <summary>
    /// Body of POST /v1.0/devices.
    /// </summary>
    public class RegisterDeviceRequest
    {
        /// <summary>
        /// Platform.
        /// </summary>
        public PlatformEnum Platform { get; set; } = PlatformEnum.Ios;

        /// <summary>
        /// Expo push token, such as ExponentPushToken[xxxxxxxxxxxxxxxxxxxxxx].
        /// </summary>
        public string Token { get; set; } = String.Empty;
    }
}

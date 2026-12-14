namespace Wink.Relay.Core.Requests
{
    using System;
    using Wink.Relay.Core.Enums;

    /// <summary>
    /// Body of POST /v1.0/devices.
    /// </summary>
    public class DeviceRegisterRequest
    {
        /// <summary>
        /// Platform of the phone.
        /// </summary>
        public PlatformEnum Platform { get; set; } = PlatformEnum.Ios;

        /// <summary>
        /// Expo push token, such as "ExponentPushToken[xxxxxxxxxxxxxxxxxxxxxx]". Required.
        /// </summary>
        public string Token { get; set; } = String.Empty;
    }
}

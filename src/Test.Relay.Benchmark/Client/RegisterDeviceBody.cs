namespace Test.Relay.Benchmark.Client
{
    using System;

    /// <summary>
    /// Body of POST /v1.0/devices.
    /// </summary>
    public class RegisterDeviceBody
    {
        /// <summary>
        /// Ios or Android.
        /// </summary>
        public string Platform { get; set; } = "Ios";

        /// <summary>
        /// Expo push token.
        /// </summary>
        public string Token { get; set; } = String.Empty;
    }
}

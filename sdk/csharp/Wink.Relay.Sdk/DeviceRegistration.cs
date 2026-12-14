namespace Wink.Relay.Sdk
{
    /// <summary>
    /// Result of registering a device.
    /// </summary>
    public class DeviceRegistration
    {
        /// <summary>
        /// The device.
        /// </summary>
        public RelayDevice Device { get; set; } = new RelayDevice();

        /// <summary>
        /// True when the device is new (201), false when the token was already registered (200).
        /// </summary>
        public bool Created { get; set; } = false;
    }
}

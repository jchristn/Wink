namespace Wink.Relay.Core.Services
{
    using Wink.Relay.Core.Models;

    /// <summary>
    /// Result of registering a device.
    /// </summary>
    public class DeviceRegisterResult
    {
        /// <summary>
        /// The device.
        /// </summary>
        public RelayDevice Device { get; set; } = new RelayDevice();

        /// <summary>
        /// True when the device is new, false when the token was already registered for this server.
        /// </summary>
        public bool Created { get; set; } = false;
    }
}

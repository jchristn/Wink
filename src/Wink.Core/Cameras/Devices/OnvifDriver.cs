namespace Wink.Core.Cameras.Devices
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// ONVIF, the standard that most network cameras speak.
    /// </summary>
    public class OnvifDriver : ICameraDriver
    {
        #region Public-Members

        /// <inheritdoc />
        public string Name
        {
            get
            {
                return OnvifClient.InterfaceName;
            }
        }

        /// <inheritdoc />
        public TimeZoneStyleEnum[] ClockStyles
        {
            get
            {
                // The standard asks for POSIX, but many cameras only read an offset.
                return new TimeZoneStyleEnum[] { TimeZoneStyleEnum.Posix, TimeZoneStyleEnum.Gmt, TimeZoneStyleEnum.GmtNow, TimeZoneStyleEnum.Utc };
            }
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public async Task<DeviceReport?> ReadAsync(DeviceTarget target, CancellationToken token)
        {
            DeviceReport report = await Client(target).ReadDeviceAsync(token).ConfigureAwait(false);
            return report.Interface.Answered ? report : null;
        }

        /// <inheritdoc />
        public Task<DeviceClock?> ReadClockAsync(DeviceTarget target, CancellationToken token)
        {
            return Client(target).ReadClockAsync(token);
        }

        /// <inheritdoc />
        public Task SetLabelAsync(DeviceTarget target, string label, CancellationToken token)
        {
            return Client(target).SetLabelAsync(label, token);
        }

        /// <inheritdoc />
        public Task SetTimeZoneAsync(DeviceTarget target, string timeZone, bool daylightSavings, DeviceClock? current, CancellationToken token)
        {
            return Client(target).SetTimeZoneAsync(timeZone, daylightSavings, current?.Mode, token);
        }

        #endregion

        #region Private-Methods

        private static OnvifClient Client(DeviceTarget target)
        {
            return new OnvifClient(target.Hostname, target.Port, target.Username, target.Password, target.TimeoutMs);
        }

        #endregion
    }
}

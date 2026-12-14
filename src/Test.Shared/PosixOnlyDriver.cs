namespace Test.Shared
{
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Cameras.Devices;

    /// <summary>
    /// ONVIF that tries only POSIX time zones, for a camera that does not read them.
    /// </summary>
    public sealed class PosixOnlyDriver : ICameraDriver
    {
        private readonly OnvifDriver _Onvif = new OnvifDriver();

        /// <inheritdoc />
        public string Name
        {
            get
            {
                return _Onvif.Name;
            }
        }

        /// <inheritdoc />
        public TimeZoneStyleEnum[] ClockStyles
        {
            get
            {
                return new TimeZoneStyleEnum[] { TimeZoneStyleEnum.Posix };
            }
        }

        /// <inheritdoc />
        public Task<DeviceReport?> ReadAsync(DeviceTarget target, CancellationToken token)
        {
            return _Onvif.ReadAsync(target, token);
        }

        /// <inheritdoc />
        public Task<DeviceClock?> ReadClockAsync(DeviceTarget target, CancellationToken token)
        {
            return _Onvif.ReadClockAsync(target, token);
        }

        /// <inheritdoc />
        public Task SetLabelAsync(DeviceTarget target, string label, CancellationToken token)
        {
            return _Onvif.SetLabelAsync(target, label, token);
        }

        /// <inheritdoc />
        public Task SetTimeZoneAsync(DeviceTarget target, string timeZone, bool daylightSavings, DeviceClock? current, CancellationToken token)
        {
            return _Onvif.SetTimeZoneAsync(target, timeZone, daylightSavings, current, token);
        }
    }
}

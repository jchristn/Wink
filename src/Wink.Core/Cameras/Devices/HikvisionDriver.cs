namespace Wink.Core.Cameras.Devices
{
    using System;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;
    using System.Xml.Linq;
    using Wink.Core.Exceptions;

    /// <summary>
    /// Hikvision ISAPI, also used by cameras sold as HiLook, Annke, LTS, and others made by Hikvision.
    /// </summary>
    public class HikvisionDriver : ICameraDriver
    {
        #region Public-Members

        /// <summary>
        /// Name, as reported to people.
        /// </summary>
        public const string InterfaceName = "Hikvision ISAPI";

        /// <inheritdoc />
        public string Name
        {
            get
            {
                return InterfaceName;
            }
        }

        /// <inheritdoc />
        public TimeZoneStyleEnum[] ClockStyles
        {
            get
            {
                return new TimeZoneStyleEnum[] { TimeZoneStyleEnum.Hikvision };
            }
        }

        #endregion

        #region Private-Members

        private static readonly string[] _Brands = new string[] { "Hikvision", "HiLook", "Annke", "LTS", "Hiwatch", "Ezviz" };
        private const string _Channel = "/ISAPI/System/Video/inputs/channels/1";
        private const string _Time = "/ISAPI/System/time";

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public async Task<DeviceReport?> ReadAsync(DeviceTarget target, CancellationToken token)
        {
            using (HttpClient http = DeviceHttp.Create(target))
            {
                DeviceAnswer info = await DeviceHttp.GetAsync(http, "/ISAPI/System/deviceInfo", token).ConfigureAwait(false);
                XElement? device = info.Ok ? DeviceXml.Parse(info.Text) : null;
                bool ours = DeviceHttp.Names(target.Manufacturer, _Brands) || (info.Refused && DeviceHttp.Names(info.Challenge, new string[] { "DS-", "Hik", "IPC" }));
                if (device == null && !ours) return null;

                DeviceReport report = new DeviceReport();
                report.Interface.Name = InterfaceName;
                report.Interface.Answered = info.Answered;
                if (device == null)
                {
                    report.Interface.NeedsSignIn = info.Refused;
                    report.Interface.Message = info.Refused ? DeviceHttp.RefusedMessage(target) : "The camera did not answer on its Hikvision interface.";
                    return report;
                }

                report.Manufacturer = "Hikvision";
                report.DeviceName = DeviceXml.Text(device, "deviceName");
                report.Model = DeviceXml.Text(device, "model");
                report.SerialNumber = DeviceXml.Text(device, "serialNumber");
                report.MacAddress = DeviceXml.Text(device, "macAddress");
                report.FirmwareVersion = DeviceXml.Text(device, "firmwareVersion");
                report.HardwareId = DeviceXml.Text(device, "hardwareVersion");

                DeviceAnswer channel = await DeviceHttp.GetAsync(http, _Channel, token).ConfigureAwait(false);
                XElement? input = channel.Ok ? DeviceXml.Parse(channel.Text) : null;
                if (input != null)
                {
                    report.Label = DeviceXml.Text(input, "name") ?? String.Empty;
                    report.Interface.CanSetLabel = true;
                }

                report.Clock = await ReadClockAsync(http, token).ConfigureAwait(false);
                report.Interface.CanSetClock = report.Clock != null;
                return report;
            }
        }

        /// <inheritdoc />
        public async Task<DeviceClock?> ReadClockAsync(DeviceTarget target, CancellationToken token)
        {
            using (HttpClient http = DeviceHttp.Create(target))
            {
                return await ReadClockAsync(http, token).ConfigureAwait(false);
            }
        }

        /// <inheritdoc />
        public async Task SetLabelAsync(DeviceTarget target, string label, CancellationToken token)
        {
            await ChangeAsync(target, _Channel, "name", label, token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task SetTimeZoneAsync(DeviceTarget target, string timeZone, bool daylightSavings, DeviceClock? current, CancellationToken token)
        {
            await ChangeAsync(target, _Time, "timeZone", timeZone, token).ConfigureAwait(false);
        }

        #endregion

        #region Private-Methods

        private static async Task<DeviceClock?> ReadClockAsync(HttpClient http, CancellationToken token)
        {
            DeviceAnswer answer = await DeviceHttp.GetAsync(http, _Time, token).ConfigureAwait(false);
            XElement? time = answer.Ok ? DeviceXml.Parse(answer.Text) : null;
            if (time == null) return null;
            return new DeviceClock
            {
                Mode = String.Equals(DeviceXml.Text(time, "timeMode"), "NTP", StringComparison.OrdinalIgnoreCase) ? "NTP" : "Manual",
                TimeZone = DeviceXml.Text(time, "timeZone"),
                LocalTime = DeviceXml.LocalTime(DeviceXml.Text(time, "localTime")),
                DaylightSavings = (DeviceXml.Text(time, "timeZone") ?? String.Empty).Contains(',', StringComparison.Ordinal)
            };
        }

        private static async Task ChangeAsync(DeviceTarget target, string path, string element, string value, CancellationToken token)
        {
            // ISAPI changes a whole document: read it, change one element, and send it back.
            using (HttpClient http = DeviceHttp.Create(target))
            {
                DeviceAnswer read = await DeviceHttp.GetAsync(http, path, token).ConfigureAwait(false);
                XElement? document = read.Ok ? DeviceXml.Parse(read.Text) : null;
                if (document == null) throw new WinkException(read.Refused ? DeviceHttp.RefusedMessage(target) : "The camera did not send its settings.");
                if (!DeviceXml.Set(document, element, value)) throw new WinkException("The camera does not have this setting.");
                DeviceAnswer written = await DeviceHttp.SendAsync(http, HttpMethod.Put, path, document.ToString(SaveOptions.DisableFormatting), "application/xml", token).ConfigureAwait(false);
                if (!written.Ok) throw new WinkException(written.Refused ? DeviceHttp.RefusedMessage(target) : "The camera refused the change: " + (DeviceXml.Text(DeviceXml.Parse(written.Text), "statusString") ?? "HTTP " + written.Status) + ".");
            }
        }

        #endregion
    }
}

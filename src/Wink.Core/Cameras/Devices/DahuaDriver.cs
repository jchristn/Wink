namespace Wink.Core.Cameras.Devices
{
    using System;
    using System.Collections.Generic;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Exceptions;

    /// <summary>
    /// The Dahua HTTP API, also used by cameras sold as Amcrest, Lorex, IC Realtime, and older FLIR models, among others.
    /// The clock is set over ONVIF, because this interface numbers its time zones in a table that differs by firmware.
    /// </summary>
    public class DahuaDriver : ICameraDriver
    {
        #region Public-Members

        /// <summary>
        /// Name, as reported to people.
        /// </summary>
        public const string InterfaceName = "Dahua HTTP API";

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
                return Array.Empty<TimeZoneStyleEnum>();
            }
        }

        #endregion

        #region Private-Members

        private static readonly string[] _Brands = new string[] { "Dahua", "Amcrest", "Lorex", "FLIR", "IC Realtime", "IMOU", "Speco", "Q-See", "Honeywell" };

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public async Task<DeviceReport?> ReadAsync(DeviceTarget target, CancellationToken token)
        {
            using (HttpClient http = DeviceHttp.Create(target))
            {
                DeviceAnswer system = await DeviceHttp.GetAsync(http, "/cgi-bin/magicBox.cgi?action=getSystemInfo", token).ConfigureAwait(false);
                Dictionary<string, string> info = KeyValueText.Parse(system.Ok ? system.Text : null);
                bool answered = info.ContainsKey("serialNumber") || info.ContainsKey("deviceType");
                bool ours = DeviceHttp.Names(target.Manufacturer, _Brands) || (system.Refused && DeviceHttp.Names(system.Challenge, new string[] { "Device_CGI", "Login to" }));
                if (!answered && !ours) return null;

                DeviceReport report = new DeviceReport();
                report.Interface.Name = InterfaceName;
                report.Interface.Answered = system.Answered;
                if (!answered)
                {
                    report.Interface.NeedsSignIn = system.Refused;
                    report.Interface.Message = system.Refused ? DeviceHttp.RefusedMessage(target) : "The camera did not answer on its Dahua interface.";
                    return report;
                }

                report.Model = KeyValueText.Get(info, "deviceType");
                report.SerialNumber = KeyValueText.Get(info, "serialNumber");
                report.HardwareId = KeyValueText.Get(info, "hardwareVersion");
                report.Manufacturer = KeyValueText.Get(KeyValueText.Parse((await DeviceHttp.GetAsync(http, "/cgi-bin/magicBox.cgi?action=getVendor", token).ConfigureAwait(false)).Text), "vendor");
                report.FirmwareVersion = KeyValueText.Get(KeyValueText.Parse((await DeviceHttp.GetAsync(http, "/cgi-bin/magicBox.cgi?action=getSoftwareVersion", token).ConfigureAwait(false)).Text), "version");
                report.DeviceName = KeyValueText.Get(KeyValueText.Parse((await DeviceHttp.GetAsync(http, "/cgi-bin/magicBox.cgi?action=getMachineName", token).ConfigureAwait(false)).Text), "name");
                report.MacAddress = KeyValueText.Get(KeyValueText.Parse((await DeviceHttp.GetAsync(http, "/cgi-bin/configManager.cgi?action=getConfig&name=Network", token).ConfigureAwait(false)).Text), "table.Network.eth0.PhysicalAddress");

                DeviceAnswer title = await DeviceHttp.GetAsync(http, "/cgi-bin/configManager.cgi?action=getConfig&name=ChannelTitle", token).ConfigureAwait(false);
                Dictionary<string, string> titles = KeyValueText.Parse(title.Ok ? title.Text : null);
                if (titles.ContainsKey("table.ChannelTitle[0].Name"))
                {
                    report.Label = titles["table.ChannelTitle[0].Name"].Trim();
                    report.Interface.CanSetLabel = true;
                }

                report.Clock = await ReadClockAsync(http, token).ConfigureAwait(false);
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
            using (HttpClient http = DeviceHttp.Create(target))
            {
                DeviceAnswer answer = await DeviceHttp.GetAsync(http, "/cgi-bin/configManager.cgi?action=setConfig&ChannelTitle[0].Name=" + Uri.EscapeDataString(label), token).ConfigureAwait(false);
                if (!answer.Ok || !answer.Text.Trim().StartsWith("OK", StringComparison.OrdinalIgnoreCase))
                    throw new WinkException(answer.Refused ? DeviceHttp.RefusedMessage(target) : "The camera refused the change: " + (answer.Answered ? answer.Text.Trim() : "it did not answer") + ".");
            }
        }

        /// <inheritdoc />
        public Task SetTimeZoneAsync(DeviceTarget target, string timeZone, bool daylightSavings, DeviceClock? current, CancellationToken token)
        {
            throw new WinkException("The Dahua interface does not set the time zone. Wink uses ONVIF for it.");
        }

        #endregion

        #region Private-Methods

        private static async Task<DeviceClock?> ReadClockAsync(HttpClient http, CancellationToken token)
        {
            DeviceAnswer answer = await DeviceHttp.GetAsync(http, "/cgi-bin/global.cgi?action=getCurrentTime", token).ConfigureAwait(false);
            DateTime? local = answer.Ok ? DeviceXml.LocalTime(KeyValueText.Get(KeyValueText.Parse(answer.Text), "result")) : null;
            if (local == null) return null;
            Dictionary<string, string> ntp = KeyValueText.Parse((await DeviceHttp.GetAsync(http, "/cgi-bin/configManager.cgi?action=getConfig&name=NTP", token).ConfigureAwait(false)).Text);
            return new DeviceClock
            {
                LocalTime = local,
                Mode = String.Equals(KeyValueText.Get(ntp, "table.NTP.Enable"), "true", StringComparison.OrdinalIgnoreCase) ? "NTP" : (ntp.Count > 0 ? "Manual" : null),
                TimeZone = KeyValueText.Get(ntp, "table.NTP.TimeZoneDesc")
            };
        }

        #endregion
    }
}

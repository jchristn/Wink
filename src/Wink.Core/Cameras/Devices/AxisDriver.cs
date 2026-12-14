namespace Wink.Core.Cameras.Devices
{
    using System;
    using System.Collections.Generic;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Core.Exceptions;

    /// <summary>
    /// Axis VAPIX parameters.
    /// </summary>
    public class AxisDriver : ICameraDriver
    {
        #region Public-Members

        /// <summary>
        /// Name, as reported to people.
        /// </summary>
        public const string InterfaceName = "Axis VAPIX";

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
                return new TimeZoneStyleEnum[] { TimeZoneStyleEnum.Posix };
            }
        }

        #endregion

        #region Private-Members

        private const string _List = "/axis-cgi/param.cgi?action=list&group=root.Brand,root.Properties.Firmware,root.Properties.System,root.Image.I0.Text,root.Time,root.Network.eth0.MACAddress";
        private const string _Text = "root.Image.I0.Text.String";
        private const string _Zone = "root.Time.POSIXTimeZone";

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public async Task<DeviceReport?> ReadAsync(DeviceTarget target, CancellationToken token)
        {
            using (HttpClient http = DeviceHttp.Create(target))
            {
                DeviceAnswer list = await DeviceHttp.GetAsync(http, _List, token).ConfigureAwait(false);
                Dictionary<string, string> values = KeyValueText.Parse(list.Ok ? list.Text : null);
                bool answered = values.ContainsKey("root.Brand.Brand");
                bool ours = DeviceHttp.Names(target.Manufacturer, new string[] { "Axis" }) || (list.Refused && DeviceHttp.Names(list.Challenge, new string[] { "AXIS" }));
                if (!answered && !ours) return null;

                DeviceReport report = new DeviceReport();
                report.Interface.Name = InterfaceName;
                report.Interface.Answered = list.Answered;
                if (!answered)
                {
                    report.Interface.NeedsSignIn = list.Refused;
                    report.Interface.Message = list.Refused ? DeviceHttp.RefusedMessage(target) : "The camera did not answer on its Axis interface.";
                    return report;
                }

                report.Manufacturer = KeyValueText.Get(values, "root.Brand.Brand");
                report.Model = KeyValueText.Get(values, "root.Brand.ProdNbr") ?? KeyValueText.Get(values, "root.Brand.ProdFullName");
                report.FirmwareVersion = KeyValueText.Get(values, "root.Properties.Firmware.Version");
                report.SerialNumber = KeyValueText.Get(values, "root.Properties.System.SerialNumber");
                report.MacAddress = KeyValueText.Get(values, "root.Network.eth0.MACAddress");
                if (values.ContainsKey(_Text))
                {
                    report.Label = values[_Text].Trim();
                    report.Interface.CanSetLabel = true;
                }

                if (values.ContainsKey(_Zone))
                {
                    report.Clock = new DeviceClock { TimeZone = KeyValueText.Get(values, _Zone), Mode = KeyValueText.Get(values, "root.Time.SyncSource") };
                    report.Interface.CanSetClock = true;
                }

                return report;
            }
        }

        /// <inheritdoc />
        public Task<DeviceClock?> ReadClockAsync(DeviceTarget target, CancellationToken token)
        {
            // VAPIX reports the time in a format that differs by firmware, so the time itself is read over ONVIF.
            return Task.FromResult<DeviceClock?>(null);
        }

        /// <inheritdoc />
        public Task SetLabelAsync(DeviceTarget target, string label, CancellationToken token)
        {
            return UpdateAsync(target, "Image.I0.Text.String=" + Uri.EscapeDataString(label) + "&Image.I0.Text.TextEnabled=" + (label.Length > 0 ? "yes" : "no"), token);
        }

        /// <inheritdoc />
        public Task SetTimeZoneAsync(DeviceTarget target, string timeZone, bool daylightSavings, DeviceClock? current, CancellationToken token)
        {
            return UpdateAsync(target, "Time.POSIXTimeZone=" + Uri.EscapeDataString(timeZone), token);
        }

        #endregion

        #region Private-Methods

        private static async Task UpdateAsync(DeviceTarget target, string query, CancellationToken token)
        {
            using (HttpClient http = DeviceHttp.Create(target))
            {
                DeviceAnswer answer = await DeviceHttp.GetAsync(http, "/axis-cgi/param.cgi?action=update&" + query, token).ConfigureAwait(false);
                if (!answer.Ok || !answer.Text.Trim().StartsWith("OK", StringComparison.OrdinalIgnoreCase))
                    throw new WinkException(answer.Refused ? DeviceHttp.RefusedMessage(target) : "The camera refused the change: " + (answer.Answered ? answer.Text.Trim() : "it did not answer") + ".");
            }
        }

        #endregion
    }
}

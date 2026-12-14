namespace Wink.Core.Cameras
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Security;
    using System.Security.Cryptography;
    using System.Text;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using System.Xml;
    using System.Xml.Linq;
    using Wink.Core.Cameras.Devices;
    using Wink.Core.Exceptions;
    using Wink.Core.Responses;

    /// <summary>
    /// Asks a camera about itself and its streams over ONVIF.
    /// </summary>
    public class OnvifClient
    {
        #region Private-Members

        private const string _DeviceNamespace = "http://www.onvif.org/ver10/device/wsdl";
        private const string _MediaNamespace = "http://www.onvif.org/ver10/media/wsdl";
        private const string _ClockRequest = "<GetSystemDateAndTime xmlns=\"" + _DeviceNamespace + "\"/>";
        private const long _MaxResponseBytes = 1048576;
        private const int _MaxProfiles = 32;
        private const string _Refused = "The camera refused the user name or password.";
        private const string _SchemaNamespace = "http://www.onvif.org/ver10/schema";

        /// <summary>
        /// Name of the interface, as reported to people.
        /// </summary>
        public const string InterfaceName = "ONVIF";

        private readonly string _Hostname;
        private readonly int _Port;
        private readonly string? _Username;
        private readonly string? _Password;
        private readonly int _TimeoutMs;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="hostname">Hostname or IP address.</param>
        /// <param name="port">ONVIF port.</param>
        /// <param name="username">User name, or null.</param>
        /// <param name="password">Password, or null.</param>
        /// <param name="timeoutMs">Milliseconds to wait for each answer.</param>
        /// <exception cref="ArgumentException">Thrown when the hostname is not valid.</exception>
        public OnvifClient(string hostname, int port, string? username, string? password, int timeoutMs)
        {
            if (Uri.CheckHostName(hostname) == UriHostNameType.Unknown) throw new ArgumentException("'" + hostname + "' is not a valid hostname or IP address.");
            _Hostname = hostname.Contains(':') ? "[" + hostname.Trim('[', ']') + "]" : hostname;
            _Port = Math.Clamp(port, 1, 65535);
            _Username = username;
            _Password = password;
            _TimeoutMs = timeoutMs;
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Read the device information and stream profiles.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Result.</returns>
        /// <exception cref="WinkException">Thrown when the camera does not answer, refuses the credentials, or sends something unreadable.</exception>
        public async Task<OnvifProbeResult> ProbeAsync(CancellationToken token = default)
        {
            CredentialCache credentials = new CredentialCache();
            Uri device = new Uri("http://" + _Hostname + ":" + _Port + "/onvif/device_service");
            if (!String.IsNullOrEmpty(_Username)) credentials.Add(new Uri("http://" + _Hostname + ":" + _Port), "Digest", new NetworkCredential(_Username, _Password));

            using (SocketsHttpHandler handler = new SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = false, Credentials = credentials, ConnectTimeout = TimeSpan.FromMilliseconds(_TimeoutMs) })
            using (HttpClient http = new HttpClient(handler) { Timeout = TimeSpan.FromMilliseconds(_TimeoutMs), MaxResponseContentBufferSize = _MaxResponseBytes })
            {
                TimeSpan clockOffset = await ClockOffsetAsync(http, device, token).ConfigureAwait(false);
                XElement information = await CallAsync(http, device, "<GetDeviceInformation xmlns=\"" + _DeviceNamespace + "\"/>", clockOffset, token).ConfigureAwait(false);
                XElement capabilities = await CallAsync(http, device, "<GetCapabilities xmlns=\"" + _DeviceNamespace + "\"><Category>Media</Category></GetCapabilities>", clockOffset, token).ConfigureAwait(false);

                OnvifProbeResult result = new OnvifProbeResult
                {
                    Manufacturer = Text(information, "Manufacturer"),
                    Model = Text(information, "Model"),
                    FirmwareVersion = Text(information, "FirmwareVersion"),
                    SerialNumber = Text(information, "SerialNumber")
                };

                Uri media = MediaService(capabilities, device);
                XElement profiles = await CallAsync(http, media, "<GetProfiles xmlns=\"" + _MediaNamespace + "\"/>", clockOffset, token).ConfigureAwait(false);
                foreach (XElement profile in profiles.Descendants().Where(e => e.Name.LocalName == "Profiles").Take(_MaxProfiles))
                {
                    CameraStreamProfile? parsed = await ReadProfileAsync(http, media, profile, clockOffset, token).ConfigureAwait(false);
                    if (parsed != null) result.Profiles.Add(parsed);
                }

                result.Profiles = result.Profiles.OrderByDescending(p => (long)p.Width * p.Height).ToList();
                return result;
            }
        }

        /// <summary>
        /// Read what the camera says about itself: device information, network address, services, clock, and the text on
        /// its picture. Parts the camera does not offer are left empty.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Report. Never throws for a camera that does not answer or refuses the sign-in.</returns>
        public async Task<DeviceReport> ReadDeviceAsync(CancellationToken token = default)
        {
            DeviceReport report = new DeviceReport();
            report.Interface.Name = InterfaceName;
            Uri device = DeviceService();
            using (HttpClient http = CreateHttp())
            {
                try
                {
                    TimeSpan clockOffset = await ClockOffsetAsync(http, device, token).ConfigureAwait(false);
                    report.Clock = await TryClockAsync(http, device, clockOffset, token).ConfigureAwait(false);
                    report.Interface.Answered = true;
                    XElement information = await CallAsync(http, device, "<GetDeviceInformation xmlns=\"" + _DeviceNamespace + "\"/>", clockOffset, token).ConfigureAwait(false);
                    report.Manufacturer = Text(information, "Manufacturer");
                    report.Model = Text(information, "Model");
                    report.FirmwareVersion = Text(information, "FirmwareVersion");
                    report.SerialNumber = Text(information, "SerialNumber");
                    report.HardwareId = Text(information, "HardwareId");
                    report.Interface.CanSetClock = report.Clock != null;

                    XElement? network = await TryCallAsync(http, device, "<GetNetworkInterfaces xmlns=\"" + _DeviceNamespace + "\"/>", clockOffset, token).ConfigureAwait(false);
                    if (network != null) report.MacAddress = Text(network, "HwAddress");

                    XElement? services = await TryCallAsync(http, device, "<GetServices xmlns=\"" + _DeviceNamespace + "\"><IncludeCapability>false</IncludeCapability></GetServices>", clockOffset, token).ConfigureAwait(false);
                    if (services != null) report.Services = ServiceNames(services);

                    XElement? osd = await FindTextOsdAsync(http, device, clockOffset, token).ConfigureAwait(false);
                    if (osd != null)
                    {
                        report.Label = osd.Descendants().FirstOrDefault(e => e.Name.LocalName == "PlainText")?.Value ?? String.Empty;
                        report.Interface.CanSetLabel = true;
                    }
                }
                catch (WinkException ex)
                {
                    report.Interface.NeedsSignIn = ex.Message == _Refused;
                    report.Interface.Message = ex.Message;
                }
            }

            return report;
        }

        /// <summary>
        /// Read the camera clock.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Clock, or null when the camera does not report it.</returns>
        public async Task<DeviceClock?> ReadClockAsync(CancellationToken token = default)
        {
            Uri device = DeviceService();
            using (HttpClient http = CreateHttp())
            {
                TimeSpan clockOffset = await ClockOffsetAsync(http, device, token).ConfigureAwait(false);
                return await TryClockAsync(http, device, clockOffset, token).ConfigureAwait(false);
            }
        }

        /// <summary>
        /// Set the time zone of the camera clock. A clock that the camera sets itself over NTP stays so; a manual clock is
        /// also set to the time of this server.
        /// </summary>
        /// <param name="timeZone">Time zone, written as the camera expects.</param>
        /// <param name="daylightSavings">Whether the zone has daylight saving time.</param>
        /// <param name="mode">Clock mode to keep: NTP or Manual.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="WinkException">Thrown when the camera refuses.</exception>
        public async Task SetTimeZoneAsync(string timeZone, bool daylightSavings, string? mode, CancellationToken token = default)
        {
            string type = String.Equals(mode, "NTP", StringComparison.OrdinalIgnoreCase) ? "NTP" : "Manual";
            StringBuilder body = new StringBuilder("<SetSystemDateAndTime xmlns=\"" + _DeviceNamespace + "\"><DateTimeType>" + type + "</DateTimeType>");
            body.Append("<DaylightSavings>" + (daylightSavings ? "true" : "false") + "</DaylightSavings>");
            body.Append("<TimeZone><TZ xmlns=\"" + _SchemaNamespace + "\">" + SecurityElement.Escape(timeZone) + "</TZ></TimeZone>");
            if (type == "Manual")
            {
                DateTime now = DateTime.UtcNow;
                body.Append("<UTCDateTime><Time xmlns=\"" + _SchemaNamespace + "\"><Hour>" + now.Hour + "</Hour><Minute>" + now.Minute + "</Minute><Second>" + now.Second + "</Second></Time>");
                body.Append("<Date xmlns=\"" + _SchemaNamespace + "\"><Year>" + now.Year + "</Year><Month>" + now.Month + "</Month><Day>" + now.Day + "</Day></Date></UTCDateTime>");
            }

            body.Append("</SetSystemDateAndTime>");
            Uri device = DeviceService();
            using (HttpClient http = CreateHttp())
            {
                TimeSpan clockOffset = await ClockOffsetAsync(http, device, token).ConfigureAwait(false);
                await CallAsync(http, device, body.ToString(), clockOffset, token).ConfigureAwait(false);
            }
        }

        /// <summary>
        /// Change the text that the camera writes on its picture.
        /// </summary>
        /// <param name="label">Text.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="WinkException">Thrown when the camera has no text to change, or refuses.</exception>
        public async Task SetLabelAsync(string label, CancellationToken token = default)
        {
            Uri device = DeviceService();
            using (HttpClient http = CreateHttp())
            {
                TimeSpan clockOffset = await ClockOffsetAsync(http, device, token).ConfigureAwait(false);
                XElement osd = await FindTextOsdAsync(http, device, clockOffset, token).ConfigureAwait(false) ?? throw new WinkException("The camera has no text on its picture that ONVIF can change.");
                foreach (XElement text in osd.Descendants().Where(e => e.Name.LocalName == "PlainText")) text.Value = label;
                XElement request = new XElement(XName.Get("OSD", _MediaNamespace), osd.Attributes().Where(a => !a.IsNamespaceDeclaration), osd.Elements());
                Uri media = MediaService(await CallAsync(http, device, "<GetCapabilities xmlns=\"" + _DeviceNamespace + "\"><Category>Media</Category></GetCapabilities>", clockOffset, token).ConfigureAwait(false), device);
                await CallAsync(http, media, "<SetOSD xmlns=\"" + _MediaNamespace + "\">" + request.ToString(SaveOptions.DisableFormatting) + "</SetOSD>", clockOffset, token).ConfigureAwait(false);
            }
        }

        /// <summary>
        /// Whether ONVIF answers on a port. Asks for the camera clock, which needs no sign-in, and never sends credentials.
        /// </summary>
        /// <param name="address">Address.</param>
        /// <param name="port">Port.</param>
        /// <param name="connectTimeoutMs">Milliseconds to wait for the connection.</param>
        /// <param name="answerTimeoutMs">Milliseconds to wait for the answer.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>True when the device speaks ONVIF. Never throws for a device that does not answer.</returns>
        public static async Task<bool> AnswersAsync(IPAddress address, int port, int connectTimeoutMs, int answerTimeoutMs, CancellationToken token = default)
        {
            if (address == null) throw new ArgumentNullException(nameof(address));
            if (await TcpProbe.AskAsync(address, port, null, connectTimeoutMs, answerTimeoutMs, token).ConfigureAwait(false) == null) return false;

            Uri device = new Uri("http://" + address + ":" + port.ToString(CultureInfo.InvariantCulture) + "/onvif/device_service");
            using (SocketsHttpHandler handler = new SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = false, ConnectTimeout = TimeSpan.FromMilliseconds(connectTimeoutMs) })
            using (HttpClient http = new HttpClient(handler) { Timeout = TimeSpan.FromMilliseconds(answerTimeoutMs), MaxResponseContentBufferSize = _MaxResponseBytes })
            using (StringContent content = new StringContent(Envelope(String.Empty, _ClockRequest), Encoding.UTF8, "application/soap+xml"))
            {
                try
                {
                    using (HttpResponseMessage response = await http.PostAsync(device, content, token).ConfigureAwait(false))
                    {
                        string text = await response.Content.ReadAsStringAsync(token).ConfigureAwait(false);

                        // A fault also counts: some cameras ask for a sign-in even here.
                        XElement root = Parse(text, response.StatusCode);
                        return root.Name.LocalName == "Envelope" && (response.IsSuccessStatusCode || text.Contains("onvif.org", StringComparison.OrdinalIgnoreCase));
                    }
                }
                catch (Exception ex) when (ex is HttpRequestException || ex is WinkException || (ex is OperationCanceledException && !token.IsCancellationRequested))
                {
                    return false;
                }
            }
        }

        /// <summary>
        /// Find the port where a device serves ONVIF.
        /// </summary>
        /// <param name="address">Address.</param>
        /// <param name="ports">Ports to try, best guess first.</param>
        /// <param name="connectTimeoutMs">Milliseconds to wait for each connection.</param>
        /// <param name="answerTimeoutMs">Milliseconds to wait for each answer.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>First port in the given order that answers, or null.</returns>
        public static async Task<int?> FindPortAsync(IPAddress address, IEnumerable<int> ports, int connectTimeoutMs, int answerTimeoutMs, CancellationToken token = default)
        {
            if (ports == null) throw new ArgumentNullException(nameof(ports));
            int[] candidates = ports.Distinct().ToArray();
            bool[] answers = await Task.WhenAll(candidates.Select(p => AnswersAsync(address, p, connectTimeoutMs, answerTimeoutMs, token))).ConfigureAwait(false);
            int index = Array.IndexOf(answers, true);
            return index < 0 ? null : candidates[index];
        }

        #endregion

        #region Private-Methods

        private Uri DeviceService()
        {
            return new Uri("http://" + _Hostname + ":" + _Port + "/onvif/device_service");
        }

        private HttpClient CreateHttp()
        {
            CredentialCache credentials = new CredentialCache();
            if (!String.IsNullOrEmpty(_Username)) credentials.Add(new Uri("http://" + _Hostname + ":" + _Port), "Digest", new NetworkCredential(_Username, _Password));
            SocketsHttpHandler handler = new SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = false, Credentials = credentials, ConnectTimeout = TimeSpan.FromMilliseconds(_TimeoutMs) };
            return new HttpClient(handler, true) { Timeout = TimeSpan.FromMilliseconds(_TimeoutMs), MaxResponseContentBufferSize = _MaxResponseBytes };
        }

        private async Task<XElement?> TryCallAsync(HttpClient http, Uri service, string body, TimeSpan clockOffset, CancellationToken token)
        {
            // Optional parts: many cameras do not offer them, and some close the connection instead of answering.
            try
            {
                return await CallAsync(http, service, body, clockOffset, token).ConfigureAwait(false);
            }
            catch (WinkException ex) when (ex.Message != _Refused)
            {
                return null;
            }
        }

        private async Task<DeviceClock?> TryClockAsync(HttpClient http, Uri device, TimeSpan clockOffset, CancellationToken token)
        {
            XElement? answer = await TryCallAsync(http, device, _ClockRequest, clockOffset, token).ConfigureAwait(false);
            XElement? time = answer?.Descendants().FirstOrDefault(e => e.Name.LocalName == "SystemDateAndTime");
            if (time == null) return null;
            DeviceClock clock = new DeviceClock
            {
                Mode = Text(time, "DateTimeType"),
                TimeZone = Text(time, "TZ"),
                DaylightSavings = String.Equals(Text(time, "DaylightSavings"), "true", StringComparison.OrdinalIgnoreCase)
            };
            XElement? local = time.Descendants().FirstOrDefault(e => e.Name.LocalName == "LocalDateTime");
            if (local != null) clock.LocalTime = DateOf(local);
            return clock;
        }

        private static DateTime? DateOf(XElement parent)
        {
            int[] parts = new string[] { "Year", "Month", "Day", "Hour", "Minute", "Second" }
                .Select(name =>
                {
                    int value;
                    return Int32.TryParse(Text(parent, name), NumberStyles.None, CultureInfo.InvariantCulture, out value) ? value : -1;
                }).ToArray();
            try
            {
                return new DateTime(parts[0], parts[1], parts[2], parts[3], parts[4], Math.Min(parts[5], 59), DateTimeKind.Unspecified);
            }
            catch (ArgumentOutOfRangeException)
            {
                return null;
            }
        }

        private static List<string> ServiceNames(XElement services)
        {
            List<string> names = new List<string>();
            foreach (XElement service in services.Descendants().Where(e => e.Name.LocalName == "Service"))
            {
                string? space = Text(service, "Namespace");
                if (space == null) continue;
                string[] parts = space.TrimEnd('/').Split('/');
                string name = parts.Length > 1 ? parts[parts.Length - 2] : space;
                name = name.Length > 0 ? Char.ToUpperInvariant(name[0]) + name.Substring(1) : name;
                XElement? version = service.Elements().FirstOrDefault(e => e.Name.LocalName == "Version");
                if (version != null) name += " " + Text(version, "Major") + "." + Text(version, "Minor");
                if (!names.Contains(name)) names.Add(name);
            }

            return names;
        }

        private async Task<XElement?> FindTextOsdAsync(HttpClient http, Uri device, TimeSpan clockOffset, CancellationToken token)
        {
            XElement? capabilities = await TryCallAsync(http, device, "<GetCapabilities xmlns=\"" + _DeviceNamespace + "\"><Category>Media</Category></GetCapabilities>", clockOffset, token).ConfigureAwait(false);
            if (capabilities == null) return null;
            Uri media = MediaService(capabilities, device);
            XElement? sources = await TryCallAsync(http, media, "<GetVideoSourceConfigurations xmlns=\"" + _MediaNamespace + "\"/>", clockOffset, token).ConfigureAwait(false);
            string? source = sources?.Descendants().FirstOrDefault(e => e.Name.LocalName == "Configurations")?.Attribute("token")?.Value;
            if (source == null) return null;
            XElement? osds = await TryCallAsync(http, media, "<GetOSDs xmlns=\"" + _MediaNamespace + "\"><ConfigurationToken>" + SecurityElement.Escape(source) + "</ConfigurationToken></GetOSDs>", clockOffset, token).ConfigureAwait(false);
            if (osds == null) return null;

            // The camera name is a plain text OSD. Date and time OSDs are written by the camera from its clock.
            return osds.Descendants().Where(e => e.Name.LocalName == "OSDs").FirstOrDefault(o =>
            {
                XElement? text = o.Elements().FirstOrDefault(e => e.Name.LocalName == "TextString");
                return text != null && Text(text, "Type") == "Plain";
            });
        }

        private async Task<CameraStreamProfile?> ReadProfileAsync(HttpClient http, Uri media, XElement profile, TimeSpan clockOffset, CancellationToken token)
        {
            string? profileToken = profile.Attribute("token")?.Value;
            XElement? encoder = profile.Elements().FirstOrDefault(e => e.Name.LocalName == "VideoEncoderConfiguration");
            if (profileToken == null || encoder == null) return null;

            XElement answer = await CallAsync(http, media,
                "<GetStreamUri xmlns=\"" + _MediaNamespace + "\"><StreamSetup><Stream xmlns=\"http://www.onvif.org/ver10/schema\">RTP-Unicast</Stream>"
                + "<Transport xmlns=\"http://www.onvif.org/ver10/schema\"><Protocol>RTSP</Protocol></Transport></StreamSetup><ProfileToken>" + SecurityElement.Escape(profileToken) + "</ProfileToken></GetStreamUri>",
                clockOffset, token).ConfigureAwait(false);

            string? url = Text(answer, "Uri");
            Uri? parsed;
            if (url == null || !Uri.TryCreate(url, UriKind.Absolute, out parsed)) return null;

            int width;
            int height;
            Int32.TryParse(Text(encoder, "Width"), NumberStyles.None, CultureInfo.InvariantCulture, out width);
            Int32.TryParse(Text(encoder, "Height"), NumberStyles.None, CultureInfo.InvariantCulture, out height);
            return new CameraStreamProfile
            {
                Token = profileToken,
                Name = Text(profile, "Name"),
                Codec = Text(encoder, "Encoding"),
                Width = width,
                Height = height,
                Url = WithHost(StreamUrl.WithoutCredentials(parsed))
            };
        }

        private string WithHost(string url)
        {
            // Same here: a camera may name its stream with an old address or 0.0.0.0. Keep the port and the path.
            int start = url.IndexOf("://", StringComparison.Ordinal) + 3;
            int end = url.IndexOfAny(new char[] { '/', '?', '#' }, start);
            string authority = end < 0 ? url.Substring(start) : url.Substring(start, end - start);
            Match port = Regex.Match(authority, ":[0-9]{1,5}$");
            return url.Substring(0, start) + _Hostname + port.Value + (end < 0 ? String.Empty : url.Substring(end));
        }

        private Uri MediaService(XElement capabilities, Uri device)
        {
            XElement? media = capabilities.Descendants().FirstOrDefault(e => e.Name.LocalName == "Media");
            string? address = media == null ? null : Text(media, "XAddr");
            Uri? parsed;
            if (address == null || !Uri.TryCreate(address, UriKind.Absolute, out parsed)) return new Uri(device, "/onvif/media_service");

            // Cameras often report an address that is not reachable from here, so keep only the path.
            return new Uri(device, parsed.PathAndQuery);
        }

        private static async Task<TimeSpan> ClockOffsetAsync(HttpClient http, Uri device, CancellationToken token)
        {
            // Cameras reject a login that is stamped with a time far from their own clock. Reading the clock needs no login.
            XElement answer;
            try
            {
                answer = await SendAsync(http, device, _ClockRequest, String.Empty, token).ConfigureAwait(false);
            }
            catch (WinkException ex) when (ex.InnerException == null)
            {
                // The camera answered, but wants a sign-in even for its clock. The next call carries one.
                return TimeSpan.Zero;
            }

            XElement? utc = answer.Descendants().FirstOrDefault(e => e.Name.LocalName == "UTCDateTime");
            if (utc == null) return TimeSpan.Zero;

            int[] parts = new string[] { "Year", "Month", "Day", "Hour", "Minute", "Second" }
                .Select(name =>
                {
                    int value;
                    return Int32.TryParse(Text(utc, name), NumberStyles.None, CultureInfo.InvariantCulture, out value) ? value : -1;
                }).ToArray();
            try
            {
                return new DateTime(parts[0], parts[1], parts[2], parts[3], parts[4], Math.Min(parts[5], 59), DateTimeKind.Utc) - DateTime.UtcNow;
            }
            catch (ArgumentOutOfRangeException)
            {
                return TimeSpan.Zero;
            }
        }

        private Task<XElement> CallAsync(HttpClient http, Uri service, string body, TimeSpan clockOffset, CancellationToken token)
        {
            return SendAsync(http, service, body, SecurityHeader(clockOffset), token);
        }

        private string SecurityHeader(TimeSpan clockOffset)
        {
            if (String.IsNullOrEmpty(_Username)) return String.Empty;

            byte[] nonce = RandomNumberGenerator.GetBytes(16);
            string created = DateTime.UtcNow.Add(clockOffset).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

            // WS-UsernameToken requires SHA-1 here. It is the only digest that ONVIF cameras accept.
            byte[] digest = SHA1.HashData(nonce.Concat(Encoding.UTF8.GetBytes(created)).Concat(Encoding.UTF8.GetBytes(_Password ?? String.Empty)).ToArray());
            return "<s:Header><Security s:mustUnderstand=\"1\" xmlns=\"http://docs.oasis-open.org/wss/2004/01/oasis-200401-wss-wssecurity-secext-1.0.xsd\"><UsernameToken>"
                + "<Username>" + SecurityElement.Escape(_Username) + "</Username>"
                + "<Password Type=\"http://docs.oasis-open.org/wss/2004/01/oasis-200401-wss-username-token-profile-1.0#PasswordDigest\">" + Convert.ToBase64String(digest) + "</Password>"
                + "<Nonce EncodingType=\"http://docs.oasis-open.org/wss/2004/01/oasis-200401-wss-soap-message-security-1.0#Base64Binary\">" + Convert.ToBase64String(nonce) + "</Nonce>"
                + "<Created xmlns=\"http://docs.oasis-open.org/wss/2004/01/oasis-200401-wss-wssecurity-utility-1.0.xsd\">" + created + "</Created>"
                + "</UsernameToken></Security></s:Header>";
        }

        private static async Task<XElement> SendAsync(HttpClient http, Uri service, string body, string header, CancellationToken token)
        {
            string envelope = Envelope(header, body);
            try
            {
                using (StringContent content = new StringContent(envelope, Encoding.UTF8, "application/soap+xml"))
                using (HttpResponseMessage response = await http.PostAsync(service, content, token).ConfigureAwait(false))
                {
                    string text = await response.Content.ReadAsStringAsync(token).ConfigureAwait(false);
                    if (response.StatusCode == HttpStatusCode.Unauthorized) throw new WinkException(_Refused);

                    XElement root = Parse(text, response.StatusCode);
                    XElement? fault = root.Descendants().FirstOrDefault(e => e.Name.LocalName == "Fault");
                    if (fault == null) return root;

                    string detail = fault.Value.Trim();
                    if (detail.Contains("NotAuthorized", StringComparison.OrdinalIgnoreCase) || detail.Contains("Unauthorized", StringComparison.OrdinalIgnoreCase)) throw new WinkException(_Refused);
                    throw new WinkException("The camera returned an error: " + (detail.Length > 200 ? detail.Substring(0, 200) : detail));
                }
            }
            catch (HttpRequestException ex)
            {
                throw new WinkException("The camera did not answer at " + service.Host + ":" + service.Port + ". " + ex.Message, ex);
            }
            catch (TaskCanceledException ex) when (!token.IsCancellationRequested)
            {
                throw new WinkException("The camera did not answer at " + service.Host + ":" + service.Port + " in time.", ex);
            }
        }

        private static string Envelope(string header, string body)
        {
            return "<?xml version=\"1.0\" encoding=\"utf-8\"?><s:Envelope xmlns:s=\"http://www.w3.org/2003/05/soap-envelope\">" + header + "<s:Body>" + body + "</s:Body></s:Envelope>";
        }

        private static XElement Parse(string text, HttpStatusCode status)
        {
            try
            {
                using (StringReader reader = new StringReader(text))
                using (XmlReader xml = XmlReader.Create(reader, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
                {
                    return XElement.Load(xml);
                }
            }
            catch (XmlException ex)
            {
                throw new WinkException("The device answered with HTTP " + (int)status + " but not with ONVIF. Check the ONVIF port, and that ONVIF is turned on in the camera.", ex);
            }
        }

        private static string? Text(XElement parent, string name)
        {
            string? value = parent.Descendants().FirstOrDefault(e => e.Name.LocalName == name)?.Value.Trim();
            return String.IsNullOrEmpty(value) ? null : value;
        }

        #endregion
    }
}

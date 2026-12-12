namespace Wink.Core.Cameras
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Net.NetworkInformation;
    using System.Net.Sockets;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using System.Xml;
    using System.Xml.Linq;
    using SyslogLogging;
    using Wink.Core.Responses;

    /// <summary>
    /// Finds ONVIF cameras on the local network with WS-Discovery.
    /// </summary>
    public class OnvifDiscovery
    {
        #region Private-Members

        private const int _MaxCameras = 256;
        private const int _MaxAnswers = 4096;
        private const int _MaxText = 100;
        private const int _AddressesPerSocket = 64;
        private const string _ScopePrefix = "onvif://www.onvif.org/";

        private static readonly IPEndPoint _Multicast = new IPEndPoint(IPAddress.Parse("239.255.255.250"), 3702);

        private readonly LoggingModule _Logging;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="logging">Log.</param>
        public OnvifDiscovery(LoggingModule logging)
        {
            _Logging = logging ?? throw new ArgumentNullException(nameof(logging));
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Ask every network this machine is on, and collect the answers.
        /// </summary>
        /// <param name="timeoutMs">Milliseconds to wait for answers.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Cameras, ordered by address. Never more than 256.</returns>
        public async Task<List<DiscoveredCamera>> DiscoverAsync(int timeoutMs, CancellationToken token = default)
        {
            List<Task<List<DiscoveredCamera>>> searches = LocalAddresses().Select(a => SearchAsync(a, timeoutMs, token)).ToList();
            List<DiscoveredCamera>[] results = await Task.WhenAll(searches).ConfigureAwait(false);
            return results.SelectMany(r => r)
                .GroupBy(c => c.Hostname, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .OrderBy(c => c.Hostname, StringComparer.OrdinalIgnoreCase)
                .Take(_MaxCameras)
                .ToList();
        }

        /// <summary>
        /// Ask each address directly, and collect the answers. Unlike multicast, this also works from inside a container.
        /// </summary>
        /// <param name="addresses">Addresses to ask. Answers from other addresses are ignored.</param>
        /// <param name="port">UDP port, usually 3702.</param>
        /// <param name="timeoutMs">Milliseconds to wait for answers after the last question.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Cameras. Never more than 256.</returns>
        public async Task<List<DiscoveredCamera>> AskAsync(List<IPAddress> addresses, int port, int timeoutMs, CancellationToken token = default)
        {
            if (addresses == null) throw new ArgumentNullException(nameof(addresses));

            // Questions to addresses where nobody is stay in the send buffer for seconds, so each group gets its own socket.
            // Groups start one after the other, so that home routers keep up.
            List<Task<List<DiscoveredCamera>>> groups = addresses.Chunk(_AddressesPerSocket).Select((group, index) => AskGroupAsync(group, port, timeoutMs, index * 20, token)).ToList();
            List<DiscoveredCamera>[] results = await Task.WhenAll(groups).ConfigureAwait(false);
            return results.SelectMany(r => r).Take(_MaxCameras).ToList();
        }

        /// <summary>
        /// Read a discovery answer.
        /// </summary>
        /// <param name="xml">Answer.</param>
        /// <param name="source">Address that sent it.</param>
        /// <returns>Camera, or null when the answer is not from an ONVIF device.</returns>
        public static DiscoveredCamera? Parse(string xml, IPAddress source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));

            XElement root;
            try
            {
                using (StringReader reader = new StringReader(xml))
                using (XmlReader parser = XmlReader.Create(reader, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 65536 }))
                {
                    root = XElement.Load(parser);
                }
            }
            catch (XmlException)
            {
                return null;
            }

            char[] separators = new char[] { ' ', '\r', '\n', '\t' };
            string[] addresses = (root.Descendants().FirstOrDefault(e => e.Name.LocalName == "XAddrs")?.Value ?? String.Empty).Split(separators, StringSplitOptions.RemoveEmptyEntries);
            string[] scopes = (root.Descendants().FirstOrDefault(e => e.Name.LocalName == "Scopes")?.Value ?? String.Empty).Split(separators, StringSplitOptions.RemoveEmptyEntries);
            string types = root.Descendants().FirstOrDefault(e => e.Name.LocalName == "Types")?.Value ?? String.Empty;
            if (addresses.Length < 1) return null;

            // Printers and computers answer WS-Discovery too, even when the question asks only for cameras.
            bool onvif = types.Contains("NetworkVideo", StringComparison.OrdinalIgnoreCase) || scopes.Any(s => s.StartsWith(_ScopePrefix, StringComparison.OrdinalIgnoreCase));
            if (!onvif) return null;

            // A camera may list several addresses. Prefer the one that answered.
            List<Uri> services = new List<Uri>();
            foreach (string address in addresses)
            {
                Uri? parsed;
                if (Uri.TryCreate(address, UriKind.Absolute, out parsed) && (parsed.Scheme == "http" || parsed.Scheme == "https")) services.Add(parsed);
            }

            services = services.OrderBy(s => s.Scheme == "http" ? 0 : 1).ToList();

            if (services.Count < 1) return null;
            Uri service = services.FirstOrDefault(s => s.Host == source.ToString()) ?? services[0];
            string? name = Scope(scopes, "name");
            string? hardware = Scope(scopes, "hardware");
            return new DiscoveredCamera
            {
                Hostname = source.ToString(),
                OnvifPort = service.Port,
                ServiceUrl = service.ToString(),
                Name = name,
                Hardware = hardware,
                Location = Scope(scopes, "location"),
                Manufacturer = Scope(scopes, "manufacturer") ?? Scope(scopes, "mfr") ?? ManufacturerFrom(name, hardware),
                EndpointId = EndpointId(root)
            };
        }

        #endregion

        #region Private-Methods

        private async Task<List<DiscoveredCamera>> SearchAsync(IPAddress local, int timeoutMs, CancellationToken token)
        {
            List<DiscoveredCamera> found = new List<DiscoveredCamera>();
            try
            {
                using (UdpClient udp = new UdpClient(new IPEndPoint(local, 0)))
                using (CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(token))
                {
                    timeout.CancelAfter(timeoutMs);
                    byte[] probe = Probe();

                    // UDP can drop a packet, so ask twice.
                    await udp.SendAsync(probe, _Multicast, timeout.Token).ConfigureAwait(false);
                    await udp.SendAsync(probe, _Multicast, timeout.Token).ConfigureAwait(false);
                    while (found.Count < _MaxCameras)
                    {
                        UdpReceiveResult answer = await udp.ReceiveAsync(timeout.Token).ConfigureAwait(false);
                        DiscoveredCamera? camera = Parse(Encoding.UTF8.GetString(answer.Buffer), answer.RemoteEndPoint.Address);
                        if (camera != null && !found.Any(c => c.Hostname == camera.Hostname)) found.Add(camera);
                    }
                }
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested)
            {
                // The wait is over.
            }
            catch (SocketException ex)
            {
                _Logging.Debug("[Discovery] could not search from " + local + ": " + ex.Message);
            }

            return found;
        }

        private static List<IPAddress> LocalAddresses()
        {
            return NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback && n.SupportsMulticast)
                .SelectMany(n => n.GetIPProperties().UnicastAddresses)
                .Select(a => a.Address)
                .Where(a => a.AddressFamily == AddressFamily.InterNetwork)
                .Distinct()
                .ToList();
        }

        private async Task<List<DiscoveredCamera>> AskGroupAsync(IPAddress[] addresses, int port, int timeoutMs, int delayMs, CancellationToken token)
        {
            await Task.Delay(delayMs, token).ConfigureAwait(false);
            try
            {
                using (UdpClient udp = new UdpClient(new IPEndPoint(IPAddress.Any, 0)))
                using (CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(token))
                {
                    udp.Client.SendBufferSize = 262144;
                    Task<List<DiscoveredCamera>> answers = ReceiveAsync(udp, new HashSet<IPAddress>(addresses), timeout.Token);
                    try
                    {
                        // UDP can drop a packet, so ask twice.
                        await SendAllAsync(udp.Client, addresses, port, token).ConfigureAwait(false);
                        await SendAllAsync(udp.Client, addresses, port, token).ConfigureAwait(false);
                    }
                    finally
                    {
                        timeout.CancelAfter(token.IsCancellationRequested ? 0 : timeoutMs);
                        await answers.ConfigureAwait(false);
                    }

                    token.ThrowIfCancellationRequested();
                    return await answers.ConfigureAwait(false);
                }
            }
            catch (SocketException ex)
            {
                _Logging.Debug("[Discovery] could not ask " + addresses.Length + " address(es): " + ex.Message);
                return new List<DiscoveredCamera>();
            }
        }

        private static byte[] Probe()
        {
            return Encoding.UTF8.GetBytes(
                "<?xml version=\"1.0\" encoding=\"utf-8\"?><e:Envelope xmlns:e=\"http://www.w3.org/2003/05/soap-envelope\" xmlns:w=\"http://schemas.xmlsoap.org/ws/2004/08/addressing\" "
                + "xmlns:d=\"http://schemas.xmlsoap.org/ws/2005/04/discovery\" xmlns:dn=\"http://www.onvif.org/ver10/network/wsdl\"><e:Header><w:MessageID>uuid:" + Guid.NewGuid()
                + "</w:MessageID><w:To>urn:schemas-xmlsoap-org:ws:2005:04:discovery</w:To><w:Action>http://schemas.xmlsoap.org/ws/2005/04/discovery/Probe</w:Action></e:Header>"
                + "<e:Body><d:Probe><d:Types>dn:NetworkVideoTransmitter</d:Types></d:Probe></e:Body></e:Envelope>");
        }

        private static async Task SendAllAsync(Socket socket, IPAddress[] addresses, int port, CancellationToken token)
        {
            byte[] probe = Probe();
            for (int i = 0; i < addresses.Length; i++)
            {
                token.ThrowIfCancellationRequested();

                // Nobody is at most addresses, and some systems report that as an error. This form returns it instead of throwing.
                TaskCompletionSource sent = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                using (SocketAsyncEventArgs args = new SocketAsyncEventArgs { RemoteEndPoint = new IPEndPoint(addresses[i], port) })
                {
                    args.SetBuffer(probe, 0, probe.Length);
                    args.Completed += (sender, e) => sent.TrySetResult();
                    if (socket.SendToAsync(args)) await sent.Task.ConfigureAwait(false);
                }
            }
        }

        private static async Task<List<DiscoveredCamera>> ReceiveAsync(UdpClient udp, HashSet<IPAddress> asked, CancellationToken token)
        {
            List<DiscoveredCamera> found = new List<DiscoveredCamera>();
            for (int i = 0; i < _MaxAnswers && found.Count < _MaxCameras; i++)
            {
                try
                {
                    UdpReceiveResult answer = await udp.ReceiveAsync(token).ConfigureAwait(false);
                    IPAddress source = answer.RemoteEndPoint.Address;
                    if (!asked.Contains(source) || found.Any(c => c.Hostname == source.ToString())) continue;
                    DiscoveredCamera? camera = Parse(Encoding.UTF8.GetString(answer.Buffer), source);
                    if (camera != null) found.Add(camera);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (SocketException)
                {
                    // Windows reports here that an earlier question reached a closed port.
                }
            }

            return found;
        }

        private static string? EndpointId(XElement root)
        {
            XElement? reference = root.Descendants().FirstOrDefault(e => e.Name.LocalName == "EndpointReference");
            string? value = Clean(reference?.Descendants().FirstOrDefault(e => e.Name.LocalName == "Address")?.Value)?.ToLowerInvariant();
            if (value == null || value.Contains("anonymous", StringComparison.Ordinal)) return null;

            // The same camera may write its identifier as urn:uuid:, uuid:, or without a prefix.
            if (value.StartsWith("urn:", StringComparison.Ordinal)) value = value.Substring(4);
            if (value.StartsWith("uuid:", StringComparison.Ordinal)) value = value.Substring(5);
            return value.Any(c => c != '0' && c != '-') ? value : null;
        }

        private static string? ManufacturerFrom(string? name, string? hardware)
        {
            // Many cameras announce "HIKVISION DS-2CD2032-I" as the name and "DS-2CD2032-I" as the hardware.
            if (name == null || hardware == null || name.Length <= hardware.Length || !name.EndsWith(" " + hardware, StringComparison.OrdinalIgnoreCase)) return null;
            return Clean(name.Substring(0, name.Length - hardware.Length));
        }

        private static string? Scope(string[] scopes, string name)
        {
            string prefix = _ScopePrefix + name + "/";
            string? match = scopes.FirstOrDefault(s => s.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
            return match == null ? null : Clean(Uri.UnescapeDataString(match.Substring(prefix.Length)).Replace('_', ' '));
        }

        private static string? Clean(string? value)
        {
            if (value == null) return null;
            string text = new string(value.Where(c => !Char.IsControl(c)).ToArray()).Trim();
            if (text.Length > _MaxText) text = text.Substring(0, _MaxText).Trim();
            return text.Length < 1 ? null : text;
        }

        #endregion
    }
}

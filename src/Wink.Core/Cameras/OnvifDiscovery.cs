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
                using (XmlReader parser = XmlReader.Create(reader, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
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
            if (addresses.Length < 1) return null;

            // A camera may list several addresses. Prefer the one that answered.
            List<Uri> services = new List<Uri>();
            foreach (string address in addresses)
            {
                Uri? parsed;
                if (Uri.TryCreate(address, UriKind.Absolute, out parsed) && (parsed.Scheme == "http" || parsed.Scheme == "https")) services.Add(parsed);
            }

            if (services.Count < 1) return null;
            Uri service = services.FirstOrDefault(s => s.Host == source.ToString()) ?? services[0];
            return new DiscoveredCamera
            {
                Hostname = source.ToString(),
                OnvifPort = service.Port,
                ServiceUrl = service.ToString(),
                Name = Scope(scopes, "name"),
                Hardware = Scope(scopes, "hardware"),
                Location = Scope(scopes, "location")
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
                    byte[] probe = Encoding.UTF8.GetBytes(
                        "<?xml version=\"1.0\" encoding=\"utf-8\"?><e:Envelope xmlns:e=\"http://www.w3.org/2003/05/soap-envelope\" xmlns:w=\"http://schemas.xmlsoap.org/ws/2004/08/addressing\" "
                        + "xmlns:d=\"http://schemas.xmlsoap.org/ws/2005/04/discovery\" xmlns:dn=\"http://www.onvif.org/ver10/network/wsdl\"><e:Header><w:MessageID>uuid:" + Guid.NewGuid()
                        + "</w:MessageID><w:To>urn:schemas-xmlsoap-org:ws:2005:04:discovery</w:To><w:Action>http://schemas.xmlsoap.org/ws/2005/04/discovery/Probe</w:Action></e:Header>"
                        + "<e:Body><d:Probe><d:Types>dn:NetworkVideoTransmitter</d:Types></d:Probe></e:Body></e:Envelope>");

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

        private static string? Scope(string[] scopes, string name)
        {
            string prefix = "onvif://www.onvif.org/" + name + "/";
            string? match = scopes.FirstOrDefault(s => s.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
            return match == null ? null : Uri.UnescapeDataString(match.Substring(prefix.Length)).Replace('_', ' ').Trim();
        }

        #endregion
    }
}

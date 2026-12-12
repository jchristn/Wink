namespace Test.Shared
{
    using System;
    using System.Collections.Concurrent;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Net.Sockets;
    using System.Security.Cryptography;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using System.Xml.Linq;

    /// <summary>
    /// A simulated network camera: it answers WS-Discovery, ONVIF (device information and three stream profiles), and RTSP
    /// OPTIONS and DESCRIBE. It sends no video. It can be stopped and started again on the same ports.
    /// </summary>
    public sealed class FakeNetworkCamera : IDisposable
    {
        #region Public-Members

        /// <summary>
        /// RTSP port.
        /// </summary>
        public int RtspPort { get; }

        /// <summary>
        /// ONVIF port.
        /// </summary>
        public int OnvifPort { get; }

        /// <summary>
        /// WS-Discovery port.
        /// </summary>
        public int DiscoveryPort { get; }

        /// <summary>
        /// Identifier that the camera announces.
        /// </summary>
        public string EndpointId { get; set; } = "6f1b1c2e-0000-4000-8000-00408cf30001";

        /// <summary>
        /// Whether WS-Discovery is answered.
        /// </summary>
        public bool Announces { get; set; } = true;

        /// <summary>
        /// Whether ONVIF is turned on.
        /// </summary>
        public bool HasOnvif { get; set; } = true;

        /// <summary>
        /// Whether ONVIF needs a sign-in with "viewer" and "p@ss/word".
        /// </summary>
        public bool OnvifNeedsSignIn { get; set; } = true;

        /// <summary>
        /// Whether RTSP needs a sign-in.
        /// </summary>
        public bool RtspNeedsSignIn { get; set; } = true;

        /// <summary>
        /// Whether RTSP connections are accepted but never answered, as Docker Desktop does for addresses without a device.
        /// </summary>
        public bool RtspSilent { get; set; } = false;

        /// <summary>
        /// Requests that carried a user name.
        /// </summary>
        public int SignInAttempts
        {
            get
            {
                return _SignInAttempts;
            }
        }

        /// <summary>
        /// Requests that asked for a port's ONVIF clock.
        /// </summary>
        public int ClockRequests
        {
            get
            {
                return _ClockRequests;
            }
        }

        #endregion

        #region Private-Members

        private const string _Username = "viewer";
        private const string _Password = "p@ss/word";

        private readonly IPAddress _Address;
        private readonly ConcurrentDictionary<TcpClient, bool> _Clients = new ConcurrentDictionary<TcpClient, bool>();
        private CancellationTokenSource? _Running = null;
        private TcpListener? _Rtsp = null;
        private TcpListener? _Http = null;
        private UdpClient? _Udp = null;
        private int _SignInAttempts = 0;
        private int _ClockRequests = 0;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Start a camera on free ports of 127.0.0.1.
        /// </summary>
        public FakeNetworkCamera() : this(IPAddress.Loopback, ServerFixture.FreePort(), ServerFixture.FreePort(), FreeUdpPort())
        {
        }

        /// <summary>
        /// Start a camera.
        /// </summary>
        /// <param name="address">Address to listen on.</param>
        /// <param name="rtspPort">RTSP port.</param>
        /// <param name="onvifPort">ONVIF port.</param>
        /// <param name="discoveryPort">WS-Discovery port.</param>
        public FakeNetworkCamera(IPAddress address, int rtspPort, int onvifPort, int discoveryPort)
        {
            _Address = address ?? throw new ArgumentNullException(nameof(address));
            RtspPort = rtspPort;
            OnvifPort = onvifPort;
            DiscoveryPort = discoveryPort;
            Start();
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Plug the camera in.
        /// </summary>
        public void Start()
        {
            if (_Running != null) return;
            _Running = new CancellationTokenSource();
            _Rtsp = new TcpListener(_Address, RtspPort);
            _Http = new TcpListener(_Address, OnvifPort);
            _Udp = new UdpClient(new IPEndPoint(_Address, DiscoveryPort));
            _Rtsp.Start();
            _Http.Start();
            CancellationToken token = _Running.Token;
            TcpListener rtsp = _Rtsp;
            TcpListener http = _Http;
            UdpClient udp = _Udp;
            _ = Task.Run(() => AcceptAsync(rtsp, AnswerRtspAsync, token));
            _ = Task.Run(() => AcceptAsync(http, AnswerHttpAsync, token));
            _ = Task.Run(() => AnnounceAsync(udp, token));
        }

        /// <summary>
        /// Unplug the camera.
        /// </summary>
        public void Stop()
        {
            if (_Running == null) return;
            _Running.Cancel();
            _Rtsp!.Stop();
            _Http!.Stop();
            _Udp!.Dispose();
            foreach (TcpClient client in _Clients.Keys) client.Dispose();
            _Running.Dispose();
            _Running = null;
        }

        /// <summary>
        /// Unplug the camera.
        /// </summary>
        public void Dispose()
        {
            Stop();
        }

        #endregion

        #region Private-Methods

        private static int FreeUdpPort()
        {
            using (UdpClient udp = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)))
            {
                return ((IPEndPoint)udp.Client.LocalEndPoint!).Port;
            }
        }

        private async Task AcceptAsync(TcpListener listener, Func<NetworkStream, CancellationToken, Task> answer, CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    TcpClient client = await listener.AcceptTcpClientAsync(token).ConfigureAwait(false);
                    _Clients[client] = true;
                    _ = Task.Run(async () =>
                    {
                        try
                        {
                            using (client) await answer(client.GetStream(), token).ConfigureAwait(false);
                        }
                        catch (Exception ex) when (ex is IOException || ex is SocketException || ex is ObjectDisposedException || ex is InvalidOperationException || ex is OperationCanceledException)
                        {
                        }
                        finally
                        {
                            _Clients.TryRemove(client, out _);
                        }
                    });
                }
                catch (Exception ex) when (ex is SocketException || ex is ObjectDisposedException || ex is OperationCanceledException)
                {
                    return;
                }
            }
        }

        private async Task AnswerRtspAsync(NetworkStream stream, CancellationToken token)
        {
            string request = await ReadAsync(stream, token).ConfigureAwait(false);
            if (RtspSilent) await Task.Delay(Timeout.Infinite, token).ConfigureAwait(false);
            string status = request.StartsWith("DESCRIBE", StringComparison.Ordinal) && RtspNeedsSignIn ? "401 Unauthorized\r\nWWW-Authenticate: Digest realm=\"camera\", nonce=\"1\"" : "200 OK";
            await stream.WriteAsync(Encoding.ASCII.GetBytes("RTSP/1.0 " + status + "\r\nCSeq: 1\r\n\r\n"), token).ConfigureAwait(false);
        }

        private async Task AnswerHttpAsync(NetworkStream stream, CancellationToken token)
        {
            string request = await ReadAsync(stream, token).ConfigureAwait(false);
            int body = request.IndexOf("\r\n\r\n", StringComparison.Ordinal);
            if (body < 0) return;
            string answer = HasOnvif ? Soap(request.Substring(body + 4)) : "<html>Not found</html>";
            int status = !HasOnvif ? 404 : (answer.Contains("NotAuthorized", StringComparison.Ordinal) ? 400 : 200);
            byte[] bytes = Encoding.UTF8.GetBytes(answer);
            await stream.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 " + status + " X\r\nContent-Type: application/soap+xml\r\nConnection: close\r\nContent-Length: " + bytes.Length + "\r\n\r\n"), token).ConfigureAwait(false);
            await stream.WriteAsync(bytes, token).ConfigureAwait(false);
        }

        private static async Task<string> ReadAsync(NetworkStream stream, CancellationToken token)
        {
            StringBuilder text = new StringBuilder();
            byte[] buffer = new byte[8192];
            while (true)
            {
                int read = await stream.ReadAsync(buffer, token).ConfigureAwait(false);
                if (read < 1) return text.ToString();
                text.Append(Encoding.UTF8.GetString(buffer, 0, read));
                string request = text.ToString();
                int end = request.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                if (end < 0) continue;
                string? length = request.Substring(0, end).Split("\r\n").FirstOrDefault(l => l.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase));
                if (length == null || request.Length - end - 4 >= Int32.Parse(length.Substring(15).Trim())) return request;
            }
        }

        private string Soap(string request)
        {
            XElement root = XElement.Parse(request);
            string operation = root.Elements().First(e => e.Name.LocalName == "Body").Elements().First().Name.LocalName;
            if (root.Descendants().Any(e => e.Name.LocalName == "Username")) Interlocked.Increment(ref _SignInAttempts);
            if (operation == "GetSystemDateAndTime")
            {
                Interlocked.Increment(ref _ClockRequests);
                DateTime now = DateTime.UtcNow;
                return Envelope("<GetSystemDateAndTimeResponse><UTCDateTime><Time><Hour>" + now.Hour + "</Hour><Minute>" + now.Minute + "</Minute><Second>" + now.Second + "</Second></Time><Date><Year>"
                    + now.Year + "</Year><Month>" + now.Month + "</Month><Day>" + now.Day + "</Day></Date></UTCDateTime></GetSystemDateAndTimeResponse>");
            }

            if (OnvifNeedsSignIn && !SignedIn(root)) return Envelope("<s:Fault><s:Code><s:Value>s:Sender</s:Value><s:Subcode><s:Value>ter:NotAuthorized</s:Value></s:Subcode></s:Code></s:Fault>");
            switch (operation)
            {
                case "GetDeviceInformation":
                    return Envelope("<GetDeviceInformationResponse><Manufacturer>Acme</Manufacturer><Model>PoE-4K</Model><FirmwareVersion>1.2.3</FirmwareVersion><SerialNumber>SN-42</SerialNumber></GetDeviceInformationResponse>");
                case "GetCapabilities":
                    return Envelope("<GetCapabilitiesResponse><Capabilities><Media><XAddr>http://10.99.99.99/onvif/media_service</XAddr></Media></Capabilities></GetCapabilitiesResponse>");
                case "GetProfiles":
                    return Envelope("<GetProfilesResponse>" + Profile("tiny", 176, 144) + Profile("sub", 640, 360) + Profile("main", 3840, 2160) + "</GetProfilesResponse>");
                default:
                    // The address is wrong on purpose, as it is on many real cameras.
                    string profile = root.Descendants().First(e => e.Name.LocalName == "ProfileToken").Value;
                    return Envelope("<GetStreamUriResponse><MediaUri><Uri>rtsp://10.99.99.99:" + RtspPort + "/" + profile + "?channel=1</Uri></MediaUri></GetStreamUriResponse>");
            }
        }

        private static string Profile(string token, int width, int height)
        {
            return "<Profiles token=\"" + token + "\"><Name>" + token + "</Name><VideoEncoderConfiguration><Encoding>H264</Encoding><Resolution><Width>" + width + "</Width><Height>" + height
                + "</Height></Resolution></VideoEncoderConfiguration></Profiles>";
        }

        private static string Envelope(string body)
        {
            return "<?xml version=\"1.0\" encoding=\"utf-8\"?><s:Envelope xmlns:s=\"http://www.w3.org/2003/05/soap-envelope\" xmlns=\"http://www.onvif.org/ver10/device/wsdl\"><s:Body>" + body + "</s:Body></s:Envelope>";
        }

        private static bool SignedIn(XElement root)
        {
            string username = Value(root, "Username");
            if (username != _Username) return false;
            byte[] digest = SHA1.HashData(Convert.FromBase64String(Value(root, "Nonce")).Concat(Encoding.UTF8.GetBytes(Value(root, "Created") + _Password)).ToArray());
            return Convert.ToBase64String(digest) == Value(root, "Password");
        }

        private static string Value(XElement root, string name)
        {
            return root.Descendants().FirstOrDefault(e => e.Name.LocalName == name)?.Value ?? String.Empty;
        }

        private async Task AnnounceAsync(UdpClient udp, CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    UdpReceiveResult question = await udp.ReceiveAsync(token).ConfigureAwait(false);
                    if (!Announces || !Encoding.UTF8.GetString(question.Buffer).Contains("Probe", StringComparison.Ordinal)) continue;
                    byte[] answer = Encoding.UTF8.GetBytes(Announcement("http://10.99.99.99:" + OnvifPort + "/onvif/device_service", "urn:uuid:" + EndpointId));
                    await udp.SendAsync(answer, question.RemoteEndPoint, token).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is SocketException || ex is ObjectDisposedException || ex is OperationCanceledException)
                {
                    if (token.IsCancellationRequested) return;
                }
            }
        }

        private static string Announcement(string serviceUrl, string endpoint)
        {
            return "<?xml version=\"1.0\" encoding=\"utf-8\"?><s:Envelope xmlns:s=\"http://www.w3.org/2003/05/soap-envelope\" xmlns:a=\"http://schemas.xmlsoap.org/ws/2004/08/addressing\" "
                + "xmlns:d=\"http://schemas.xmlsoap.org/ws/2005/04/discovery\" xmlns:dn=\"http://www.onvif.org/ver10/network/wsdl\"><s:Header><a:To>http://schemas.xmlsoap.org/ws/2004/08/addressing/role/anonymous</a:To></s:Header>"
                + "<s:Body><d:ProbeMatches><d:ProbeMatch><a:EndpointReference><a:Address>" + endpoint + "</a:Address></a:EndpointReference><d:Types>dn:NetworkVideoTransmitter</d:Types>"
                + "<d:Scopes>onvif://www.onvif.org/name/ACME%20PoE-4K onvif://www.onvif.org/hardware/PoE-4K onvif://www.onvif.org/location/</d:Scopes><d:XAddrs>" + serviceUrl
                + "</d:XAddrs><d:MetadataVersion>1</d:MetadataVersion></d:ProbeMatch></d:ProbeMatches></s:Body></s:Envelope>";
        }

        #endregion
    }
}

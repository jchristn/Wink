namespace Wink.Core.Cameras
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net;
    using System.Threading;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Wink.Core.Responses;

    /// <summary>
    /// Finds cameras on networks: with multicast, by asking each address for ONVIF, and by trying the RTSP ports of each address.
    /// Never sends credentials. One search at a time: the caller must not start a second one before the first has ended.
    /// </summary>
    public class CameraScanner
    {
        #region Private-Members

        private const string _Header = "[Discovery] ";
        private const int _MaxVideoOnly = 128;
        private const int _RtspAnswerTimeoutMs = 1500;
        private const int _OnvifAnswerTimeoutMs = 2500;
        private const int _RetryTimeoutMs = 1000;

        private readonly LoggingModule _Logging;
        private readonly DiscoveryOptions _Options;
        private readonly OnvifDiscovery _Onvif;
        private readonly Dictionary<string, long> _Tried = new Dictionary<string, long>(StringComparer.Ordinal);
        private readonly Queue<long> _Unanswered = new Queue<long>();
        private long _Search = 0;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="logging">Log.</param>
        /// <param name="options">Ports and limits.</param>
        public CameraScanner(LoggingModule logging, DiscoveryOptions options)
        {
            _Logging = logging ?? throw new ArgumentNullException(nameof(logging));
            _Options = options ?? throw new ArgumentNullException(nameof(options));
            _Onvif = new OnvifDiscovery(logging);
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Search.
        /// </summary>
        /// <param name="addresses">Addresses to ask for ONVIF.</param>
        /// <param name="ports">Addresses whose RTSP ports are tried. Known cameras come first, then the addresses that have waited longest, as many as the options allow.</param>
        /// <param name="known">Addresses of known cameras. Their ONVIF port is not searched again.</param>
        /// <param name="timeoutMs">Milliseconds to wait for ONVIF announcements.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Cameras, one for each address, in address order.</returns>
        public async Task<List<DiscoveredCamera>> SearchAsync(List<IPAddress> addresses, List<IPAddress> ports, HashSet<string> known, int timeoutMs, CancellationToken token = default)
        {
            if (addresses == null) throw new ArgumentNullException(nameof(addresses));
            if (ports == null) throw new ArgumentNullException(nameof(ports));
            if (known == null) throw new ArgumentNullException(nameof(known));

            Task<List<DiscoveredCamera>> announced = _Options.UseMulticast ? _Onvif.DiscoverAsync(timeoutMs, token) : Task.FromResult(new List<DiscoveredCamera>());
            Task<List<DiscoveredCamera>> asked = _Onvif.AskAsync(addresses, _Options.WsDiscoveryPort, timeoutMs, token);
            Task<List<IPAddress>> video = VideoAddressesAsync(ports, known, token);
            await Task.WhenAll(announced, asked, video).ConfigureAwait(false);

            Dictionary<string, DiscoveredCamera> found = new Dictionary<string, DiscoveredCamera>(StringComparer.Ordinal);
            foreach (DiscoveredCamera camera in asked.Result.Concat(announced.Result)) found.TryAdd(camera.Hostname, camera);

            List<IPAddress> videoOnly = video.Result.Where(a => !found.ContainsKey(a.ToString())).ToList();
            if (videoOnly.Count > _MaxVideoOnly)
            {
                // Some firewalls answer RTSP for every address. Adding hundreds of cameras that do not exist would help nobody.
                _Logging.Warn(_Header + videoOnly.Count + " addresses answer RTSP without ONVIF. They look like one firewall, so they are ignored.");
                videoOnly.RemoveAll(a => !known.Contains(a.ToString()));
            }

            DiscoveredCamera[] identified = await Task.WhenAll(videoOnly.Select(a => IdentifyAsync(a, known.Contains(a.ToString()), token))).ConfigureAwait(false);
            foreach (DiscoveredCamera camera in identified) found.TryAdd(camera.Hostname, camera);
            token.ThrowIfCancellationRequested();

            // Cheap cameras sometimes leave the factory with the same identifier. It then identifies nothing.
            foreach (IGrouping<string, DiscoveredCamera> shared in found.Values.Where(c => c.EndpointId != null).GroupBy(c => c.EndpointId!, StringComparer.Ordinal).Where(g => g.Count() > 1).ToList())
            {
                foreach (DiscoveredCamera camera in shared) camera.EndpointId = null;
            }

            return found.Values.OrderBy(c => c.Hostname, Comparer<string>.Create(CompareAddresses)).ToList();
        }

        #endregion

        #region Private-Methods

        private async Task<List<IPAddress>> VideoAddressesAsync(List<IPAddress> addresses, HashSet<string> known, CancellationToken token)
        {
            ConcurrentDictionary<IPAddress, bool> video = new ConcurrentDictionary<IPAddress, bool>();
            List<IPEndPoint> targets = NextTargets(addresses, known);
            ConcurrentQueue<long> failed = new ConcurrentQueue<long>();
            ParallelOptions parallel = new ParallelOptions { MaxDegreeOfParallelism = _Options.Concurrency, CancellationToken = token };
            await Parallel.ForEachAsync(targets, parallel, async (target, ct) =>
            {
                if (video.ContainsKey(target.Address)) return;
                if (await RtspProbe.AnswersAsync(target.Address, target.Port, _Options.ConnectTimeoutMs, _RtspAnswerTimeoutMs, ct).ConfigureAwait(false)) video[target.Address] = true;
                else failed.Enqueue(Environment.TickCount64);
            }).ConfigureAwait(false);
            foreach (long time in failed) _Unanswered.Enqueue(time);
            return video.Keys.ToList();
        }

        private List<IPEndPoint> NextTargets(List<IPAddress> addresses, HashSet<string> known)
        {
            long now = Environment.TickCount64;
            while (_Unanswered.Count > 0 && now - _Unanswered.Peek() >= _Options.UnansweredWindow.TotalMilliseconds) _Unanswered.Dequeue();

            List<IPEndPoint> all = _Options.RtspPorts.SelectMany(port => addresses.Select(a => new IPEndPoint(a, port))).ToList();
            HashSet<string> current = new HashSet<string>(all.Select(t => t.ToString()), StringComparer.Ordinal);
            foreach (string gone in _Tried.Keys.Where(t => !current.Contains(t)).ToList()) _Tried.Remove(gone);

            List<IPEndPoint> targets = all.Where(t => known.Contains(t.Address.ToString())).ToList();
            int room = Math.Max(0, _Options.MaxUnanswered - _Unanswered.Count - targets.Count);
            targets.AddRange(all.Where(t => !known.Contains(t.Address.ToString())).OrderBy(t => _Tried.GetValueOrDefault(t.ToString(), 0)).Take(room));

            // Numbers rather than times, so that targets of an earlier search always come before those of a later one.
            _Search++;
            foreach (IPEndPoint target in targets) _Tried[target.ToString()] = _Search;
            return targets;
        }

        private async Task<DiscoveredCamera> IdentifyAsync(IPAddress address, bool known, CancellationToken token)
        {
            DiscoveredCamera plain = new DiscoveredCamera { Hostname = address.ToString(), HasOnvif = false };
            if (known) return plain;

            // The first answer may have been lost in the crowd, and it tells more than the port search does.
            List<DiscoveredCamera> answers = await _Onvif.AskAsync(new List<IPAddress> { address }, _Options.WsDiscoveryPort, _RetryTimeoutMs, token).ConfigureAwait(false);
            if (answers.Count > 0) return answers[0];

            int? port = await OnvifClient.FindPortAsync(address, _Options.OnvifPorts, _Options.ConnectTimeoutMs, _OnvifAnswerTimeoutMs, token).ConfigureAwait(false);
            if (port == null) return plain;
            plain.HasOnvif = true;
            plain.OnvifPort = port.Value;
            return plain;
        }

        private static int CompareAddresses(string? left, string? right)
        {
            byte[] a = IPAddress.Parse(left!).GetAddressBytes();
            byte[] b = IPAddress.Parse(right!).GetAddressBytes();
            return a.AsSpan().SequenceCompareTo(b);
        }

        #endregion
    }
}

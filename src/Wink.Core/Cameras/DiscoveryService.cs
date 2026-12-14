namespace Wink.Core.Cameras
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Net.Sockets;
    using System.Threading;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Wink.Core.Database;
    using Wink.Core.Enums;
    using Wink.Core.Exceptions;
    using Wink.Core.Models;
    using Wink.Core.Observability;
    using Wink.Core.Requests;
    using Wink.Core.Responses;
    using Wink.Core.Security;
    using Wink.Core.Settings;

    /// <summary>
    /// Looks for cameras again and again, adds the new ones, notices when a camera has a new address, and keeps the status of
    /// cameras that Wink cannot open yet. One search runs at a time. Safe for concurrent use.
    /// </summary>
    public class DiscoveryService : IDisposable
    {
        #region Public-Members

        /// <summary>
        /// What discovery is doing. Each read returns a new object.
        /// </summary>
        public DiscoveryStatus Status
        {
            get
            {
                DiscoverySettings settings = _Settings().Discovery;
                List<NetworkRange> networks = _Networks.Current();
                lock (_StateLock)
                {
                    return new DiscoveryStatus
                    {
                        Enabled = settings.Enable,
                        Running = _Running,
                        IntervalSeconds = settings.IntervalSeconds,
                        LastRunUtc = _LastRunUtc,
                        CamerasSeen = _CamerasSeen,
                        CamerasAdded = _CamerasAdded,
                        Networks = networks.Select(n => n.ToString()).ToList(),
                        NeedsNetwork = settings.Enable && networks.Count < 1,
                        Message = Describe(settings, networks)
                    };
                }
            }
        }

        #endregion

        #region Private-Members

        private const string _Header = "[Discovery] ";
        private const int _MaxAddresses = 8192;
        private const int _MaxNewCameras = 256;
        private const int _SetupConcurrency = 8;
        private const int _SetupTimeoutMs = 5000;
        private const string _SignInMessage = "Enter the user name and password of the camera to see its video.";
        private const string _NoOnvifMessage = "Wink found video here, but ONVIF does not answer. Turn on ONVIF in the camera's own settings and sign in, or edit the camera and enter its stream address.";
        private const string _OfflineMessage = "The camera does not answer on the network.";

        private static readonly TimeSpan _SetupLimit = TimeSpan.FromSeconds(20);
        private static readonly TimeSpan _ResolveLimit = TimeSpan.FromSeconds(3);

        private readonly DatabaseDriverBase _Database;
        private readonly Func<WinkSettings> _Settings;
        private readonly LoggingModule _Logging;
        private readonly Func<Camera, CancellationToken, Task> _StartCamera;
        private readonly DiscoveryOptions _Options;
        private readonly DiscoveryNetworks _Networks;
        private readonly CameraScanner _Scanner;
        private readonly CameraSetup _Setup;
        private readonly CancellationTokenSource _Stopping = new CancellationTokenSource();
        private readonly SemaphoreSlim _SearchLock = new SemaphoreSlim(1, 1);
        private readonly SemaphoreSlim _Wake = new SemaphoreSlim(0, 1);
        private readonly Dictionary<string, int> _Missed = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly object _StateLock = new object();
        private Task? _Loop = null;
        private bool _Running = false;
        private DateTime? _LastRunUtc = null;
        private int _CamerasSeen = 0;
        private int _CamerasAdded = 0;
        private string? _Problem = null;
        private long _Started = 0;
        private long _Finished = 0;
        private bool _Disposed = false;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="protector">Encrypts and decrypts camera passwords.</param>
        /// <param name="settings">Current settings.</param>
        /// <param name="logging">Log.</param>
        /// <param name="startCamera">Starts a camera that was added with a working stream.</param>
        /// <param name="options">Ports and limits, or null for the defaults.</param>
        public DiscoveryService(DatabaseDriverBase database, SecretProtector protector, Func<WinkSettings> settings, LoggingModule logging, Func<Camera, CancellationToken, Task> startCamera, DiscoveryOptions? options = null)
        {
            _Database = database ?? throw new ArgumentNullException(nameof(database));
            _Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _Logging = logging ?? throw new ArgumentNullException(nameof(logging));
            _StartCamera = startCamera ?? throw new ArgumentNullException(nameof(startCamera));
            _Options = options ?? new DiscoveryOptions();
            _Networks = new DiscoveryNetworks(settings, _Options, logging, NetworksFile(settings().Database));
            _Scanner = new CameraScanner(logging, _Options);
            _Setup = new CameraSetup(protector, settings, _Options);
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Start searching in the background. Does nothing when already started.
        /// </summary>
        public void Start()
        {
            lock (_StateLock)
            {
                if (_Loop != null) return;
                _Networks.Load();
                _Loop = Task.Run(LoopAsync);
            }
        }

        /// <summary>
        /// Stop, and wait for a search in progress to end.
        /// </summary>
        /// <returns>Task.</returns>
        public async Task StopAsync()
        {
            _Stopping.Cancel();
            if (_Loop != null) await _Loop.ConfigureAwait(false);
            await _SearchLock.WaitAsync().ConfigureAwait(false);
            _SearchLock.Release();
        }

        /// <summary>
        /// Let the background loop search now instead of at the next interval. Returns at once. Call it after discovery settings change.
        /// </summary>
        public void SearchSoon()
        {
            lock (_StateLock)
            {
                if (!_Disposed && _Wake.CurrentCount < 1) _Wake.Release();
            }
        }

        /// <summary>
        /// Learn the home network from a request of someone who is signed in. A new network is searched soon. Cheap enough to call for every request.
        /// </summary>
        /// <param name="addressesOrHostHeaders">Host header, X-Forwarded-For header, and source address.</param>
        public void LearnFrom(params string?[] addressesOrHostHeaders)
        {
            if (!_Networks.LearnFrom(addressesOrHostHeaders)) return;
            _Logging.Info(_Header + "people open Wink on another network, so Wink now searches " + String.Join(", ", _Networks.Current()));
            SearchSoon();
        }

        /// <summary>
        /// Search now. When a search is running, waits for it first. Callers that wait together share the next search.
        /// Does nothing when discovery is turned off. A failed search is reported in the status message.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Status after the search.</returns>
        /// <exception cref="OperationCanceledException">Thrown when the token is cancelled or discovery stops.</exception>
        public async Task<DiscoveryStatus> RunOnceAsync(CancellationToken token = default)
        {
            if (!_Settings().Discovery.Enable) return Status;
            using (CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(token, _Stopping.Token))
            {
                long before = Interlocked.Read(ref _Started);
                await _SearchLock.WaitAsync(linked.Token).ConfigureAwait(false);
                try
                {
                    if (Interlocked.Read(ref _Finished) > before) return Status;
                    long number = Interlocked.Increment(ref _Started);
                    lock (_StateLock) _Running = true;
                    await SearchAsync(linked.Token).ConfigureAwait(false);
                    Interlocked.Exchange(ref _Finished, number);
                }
                finally
                {
                    lock (_StateLock) _Running = false;
                    _SearchLock.Release();
                }

                return Status;
            }
        }

        /// <summary>
        /// Release resources.
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        #endregion

        #region Protected-Methods

        /// <summary>
        /// Release resources. Call <see cref="StopAsync"/> first.
        /// </summary>
        /// <param name="disposing">True when called from Dispose.</param>
        protected virtual void Dispose(bool disposing)
        {
            lock (_StateLock)
            {
                if (_Disposed) return;
                _Disposed = true;
            }

            if (!disposing) return;
            _Stopping.Cancel();
            _Stopping.Dispose();
            _SearchLock.Dispose();
            _Wake.Dispose();
        }

        #endregion

        #region Private-Methods

        private static string NetworksFile(DatabaseSettings database)
        {
            return Path.Combine(Path.GetDirectoryName(Path.GetFullPath(database.Filename)) ?? ".", "networks.json");
        }

        private async Task LoopAsync()
        {
            CancellationToken token = _Stopping.Token;
            try
            {
                while (!token.IsCancellationRequested)
                {
                    await RunOnceAsync(token).ConfigureAwait(false);
                    await _Wake.WaitAsync(TimeSpan.FromSeconds(_Settings().Discovery.IntervalSeconds), token).ConfigureAwait(false);
                }
            }
            catch (Exception ex) when (ex is OperationCanceledException || ex is ObjectDisposedException)
            {
            }
        }

        private async Task SearchAsync(CancellationToken token)
        {
            string? problem = null;
            int seen = 0;
            int added = 0;
            try
            {
                Dictionary<string, HashSet<string>> names = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
                List<Camera> cameras = await CamerasAsync(token).ConfigureAwait(false);
                HashSet<string> known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                HashSet<IPAddress> watched = new HashSet<IPAddress>();
                foreach (Camera camera in cameras)
                {
                    HashSet<string> hosts = await HostsAsync(camera, names, token).ConfigureAwait(false);
                    known.UnionWith(hosts);
                    if (!camera.Active || HasStream(camera)) continue;

                    // Nothing else watches a camera without a stream, so look for it even outside the searched networks.
                    foreach (string host in hosts.Append(camera.DetectedHostname ?? String.Empty))
                    {
                        IPAddress? address = NetworkRange.ParseAddress(host);
                        if (address != null) watched.Add(address);
                    }
                }

                _Networks.SetCameras(known.Select(NetworkRange.ParseAddress).OfType<IPAddress>());
                _Networks.Refresh();
                DiscoverySettings settings = _Settings().Discovery;
                List<NetworkRange> networks = _Networks.Current();
                List<IPAddress> addresses = networks.SelectMany(n => n.Addresses()).Distinct().ToList();
                if (addresses.Count > _MaxAddresses)
                {
                    problem = "The networks hold " + addresses.Count + " addresses. Wink searches only the first " + _MaxAddresses + ".";
                    addresses.RemoveRange(_MaxAddresses, addresses.Count - _MaxAddresses);
                }

                List<DiscoveredCamera> found = await _Scanner.SearchAsync(addresses.Union(watched).ToList(), settings.ScanAddresses ? addresses.Union(watched).ToList() : watched.ToList(), known, settings.TimeoutMs, token).ConfigureAwait(false);
                await AskWatchedAsync(cameras, names, found, token).ConfigureAwait(false);
                seen = found.Count;
                DateTime readUtc = DateTime.UtcNow;
                List<DiscoveredCamera> unknown = await UpdateKnownAsync(found, names, token).ConfigureAwait(false);
                added = await AddAsync(unknown, readUtc, names, token).ConfigureAwait(false);
                _Logging.Debug(_Header + seen + " camera(s) seen, " + added + " added, in " + String.Join(", ", networks));
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                problem = "The last search failed: " + ex.Message;
                if (problem != _Problem) _Logging.Warn(_Header + "search failed: " + ex);
            }

            lock (_StateLock)
            {
                _LastRunUtc = DateTime.UtcNow;
                _CamerasSeen = seen;
                _CamerasAdded = added;
                _Problem = problem;
            }
        }

        private async Task AskWatchedAsync(List<Camera> cameras, Dictionary<string, HashSet<string>> names, List<DiscoveredCamera> found, CancellationToken token)
        {
            // A camera may have ONVIF on an unusual port and neither announce itself nor serve RTSP on a usual one.
            foreach (Camera camera in cameras.Where(c => c.Active && !HasStream(c)))
            {
                HashSet<string> hosts = await HostsAsync(camera, names, token).ConfigureAwait(false);
                IPAddress? address = hosts.Select(NetworkRange.ParseAddress).FirstOrDefault(a => a != null);
                if (address == null || found.Any(d => hosts.Contains(d.Hostname))) continue;
                if (await OnvifClient.AnswersAsync(address, camera.OnvifPort, _Options.ConnectTimeoutMs, _SetupTimeoutMs, token).ConfigureAwait(false))
                    found.Add(new DiscoveredCamera { Hostname = address.ToString(), OnvifPort = camera.OnvifPort });
            }
        }

        private async Task<List<DiscoveredCamera>> UpdateKnownAsync(List<DiscoveredCamera> found, Dictionary<string, HashSet<string>> names, CancellationToken token)
        {
            List<Camera> cameras = await CamerasAsync(token).ConfigureAwait(false);
            Dictionary<string, HashSet<string>> hosts = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            foreach (Camera camera in cameras) hosts[camera.Id] = await HostsAsync(camera, names, token).ConfigureAwait(false);

            HashSet<DiscoveredCamera> claimed = new HashSet<DiscoveredCamera>();
            foreach (Camera camera in cameras)
            {
                List<DiscoveredCamera> here = found.Where(d => hosts[camera.Id].Contains(d.Hostname)).ToList();
                DiscoveredCamera? home = here.FirstOrDefault(d => SameOrUnknown(d.EndpointId, camera.EndpointId));
                DiscoveredCamera? elsewhere = camera.EndpointId == null ? null : found.FirstOrDefault(d => d.EndpointId == camera.EndpointId && !here.Contains(d));
                if (elsewhere != null && cameras.Any(c => c.Id != camera.Id && hosts[c.Id].Contains(elsewhere.Hostname) && SameOrUnknown(elsewhere.EndpointId, c.EndpointId))) elsewhere = null;

                // A device with the identifier of this camera is never a new camera. When the old address answers as well, the next search decides.
                if (elsewhere != null) claimed.Add(elsewhere);
                bool moved = home == null && elsewhere != null;
                if (!moved)
                {
                    // Another identifier at the same address, and the old one nowhere: the camera was reset or replaced.
                    home ??= here.FirstOrDefault();
                    claimed.UnionWith(here);
                }

                if (!camera.Active) continue;
                try
                {
                    await UpdateAsync(camera, moved ? elsewhere : home, moved, token).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _Logging.Warn(_Header + "could not update " + camera.Name + ": " + ex.Message);
                }
            }

            foreach (string id in _Missed.Keys.Where(id => !hosts.ContainsKey(id)).ToList()) _Missed.Remove(id);
            return found.Where(d => !claimed.Contains(d)).ToList();
        }

        private async Task UpdateAsync(Camera camera, DiscoveredCamera? device, bool moved, CancellationToken token)
        {
            if (device != null)
            {
                string? detected = moved ? device.Hostname : null;
                if (camera.DetectedHostname != detected)
                {
                    await _Database.Cameras.SetDetectedHostnameAsync(camera.Id, detected, token).ConfigureAwait(false);
                    if (moved) _Logging.Info(_Header + camera.Name + " is now at " + detected + " instead of " + camera.Hostname);
                }

                if (device.EndpointId != null && device.EndpointId != camera.EndpointId)
                {
                    Camera? latest = await _Database.Cameras.ReadAsync(camera.Id, token).ConfigureAwait(false);
                    if (latest == null) return;
                    latest.EndpointId = device.EndpointId;
                    await _Database.Cameras.UpdateAsync(latest, token).ConfigureAwait(false);
                }
            }

            // A camera with a stream has a worker, which knows its status better.
            if (HasStream(camera))
            {
                _Missed.Remove(camera.Id);
                return;
            }

            CameraStatusEnum status = CameraStatusEnum.NeedsSignIn;
            string? message;
            if (device != null)
            {
                _Missed.Remove(camera.Id);
                if (moved) message = "The camera has a new address, " + device.Hostname + ". Sign in to connect to it there.";
                else if (camera.Status == CameraStatusEnum.NeedsSignIn && camera.DetectedHostname == null && camera.StatusMessage != null && !(device.HasOnvif && camera.StatusMessage == _NoOnvifMessage)) message = camera.StatusMessage;
                else message = device.HasOnvif || await HasOnvifAsync(device.Hostname, camera.OnvifPort, token).ConfigureAwait(false) ? _SignInMessage : _NoOnvifMessage;
            }
            else
            {
                int missed;
                _Missed.TryGetValue(camera.Id, out missed);
                _Missed[camera.Id] = ++missed;
                if (missed < _Options.MissesBeforeOffline || camera.Status == CameraStatusEnum.Offline) return;
                status = CameraStatusEnum.Offline;
                message = _OfflineMessage;
            }

            // Someone may have signed in since the list was read. Then the worker owns the status.
            Camera? current = await _Database.Cameras.ReadAsync(camera.Id, token).ConfigureAwait(false);
            if (current == null || !current.Active || HasStream(current)) return;
            await _Database.Cameras.SetStatusAsync(camera.Id, status, message, device != null ? DateTime.UtcNow : null, token).ConfigureAwait(false);
            if (status == CameraStatusEnum.Offline && current.Status != CameraStatusEnum.Unknown) await RaiseAsync(camera, CameraEventTypeEnum.CameraOffline, camera.Name + " went offline", token).ConfigureAwait(false);
            if (status == CameraStatusEnum.NeedsSignIn && current.Status == CameraStatusEnum.Offline) await RaiseAsync(camera, CameraEventTypeEnum.CameraOnline, camera.Name + " is back online", token).ConfigureAwait(false);
        }

        private async Task<int> AddAsync(List<DiscoveredCamera> unknown, DateTime readUtc, Dictionary<string, HashSet<string>> names, CancellationToken token)
        {
            if (unknown.Count < 1) return 0;

            List<Camera> prepared = new List<Camera>();
            using (SemaphoreSlim slots = new SemaphoreSlim(_SetupConcurrency, _SetupConcurrency))
            {
                prepared.AddRange(await Task.WhenAll(unknown.Take(_MaxNewCameras).Select(d => PrepareAsync(d, slots, token))).ConfigureAwait(false));
            }

            // Someone may have added the same camera by hand while this search ran.
            List<Camera> cameras = await CamerasAsync(token).ConfigureAwait(false);
            HashSet<string> addresses = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Camera camera in cameras.Where(c => c.LastUpdateUtc >= readUtc)) addresses.UnionWith(await HostsAsync(camera, names, token).ConfigureAwait(false));

            int added = 0;
            foreach (Camera camera in prepared)
            {
                if (addresses.Contains(camera.Hostname!)) continue;
                try
                {
                    if (cameras.Any(c => String.Equals(c.Name, camera.Name, StringComparison.OrdinalIgnoreCase)))
                    {
                        string suffix = " (" + camera.Hostname + ")";
                        camera.Name = (camera.Name.Length + suffix.Length > 128 ? camera.Name.Substring(0, 128 - suffix.Length) : camera.Name) + suffix;
                    }

                    await _Database.Cameras.CreateAsync(camera, token).ConfigureAwait(false);
                    cameras.Add(camera);
                    added++;
                    _Logging.Info(_Header + "found " + camera.Name + " at " + camera.Hostname + (HasStream(camera) ? String.Empty : ". It needs a sign-in"));
                    await RaiseAsync(camera, CameraEventTypeEnum.CameraDiscovered, "Found " + camera.Name + " at " + camera.Hostname, token).ConfigureAwait(false);
                    if (HasStream(camera)) await _StartCamera(camera, token).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _Logging.Warn(_Header + "could not add the camera at " + camera.Hostname + ": " + ex.Message);
                }
            }

            return added;
        }

        private async Task<Camera> PrepareAsync(DiscoveredCamera device, SemaphoreSlim slots, CancellationToken token)
        {
            DateTime now = DateTime.UtcNow;
            Camera camera = new Camera
            {
                Name = CameraSetup.NameFor(device.Manufacturer, device.Hardware ?? device.Name, device.Hostname),
                Hostname = device.Hostname,
                OnvifPort = device.OnvifPort,
                EndpointId = device.EndpointId,
                Manufacturer = device.Manufacturer,
                Model = device.Hardware,
                IsNew = true,
                DiscoveredUtc = now,
                LastSeenUtc = now,
                Status = CameraStatusEnum.NeedsSignIn,
                StatusMessage = device.HasOnvif ? _SignInMessage : _NoOnvifMessage
            };
            if (!device.HasOnvif) return camera;

            await slots.WaitAsync(token).ConfigureAwait(false);
            try
            {
                using (CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(token))
                {
                    // Some cameras need no sign-in. One try without credentials cannot lock an account.
                    limit.CancelAfter(_SetupLimit);
                    await _Setup.ReadAsync(camera, device.Hostname, null, null, _SetupTimeoutMs, limit.Token).ConfigureAwait(false);
                    camera.Name = CameraSetup.NameFor(camera.Manufacturer, camera.Model, device.Hostname);

                    // ONVIF may be open while the video itself is not.
                    if (!await RtspProbe.NeedsSignInAsync(camera.MainStreamUrl!, _SetupTimeoutMs, limit.Token).ConfigureAwait(false)) return camera;
                    camera.MainStreamUrl = null;
                    camera.SubStreamUrl = null;
                    camera.Status = CameraStatusEnum.NeedsSignIn;
                    camera.StatusMessage = _SignInMessage;
                }
            }
            catch (WinkException ex)
            {
                _Logging.Debug(_Header + device.Hostname + " needs a sign-in: " + ex.Message);
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested)
            {
                _Logging.Debug(_Header + device.Hostname + " was too slow to read without a sign-in");
            }
            finally
            {
                slots.Release();
            }

            return camera;
        }

        private async Task RaiseAsync(Camera camera, CameraEventTypeEnum type, string message, CancellationToken token)
        {
            DateTime now = DateTime.UtcNow;
            await _Database.Events.CreateAsync(new CameraEvent { CameraId = camera.Id, EventType = type, StartUtc = now, EndUtc = now, Message = message }, token).ConfigureAwait(false);
            WinkMetrics.RecordEvent(type.ToString());
            if (type != CameraEventTypeEnum.CameraDiscovered) _Logging.Info(_Header + message);
        }

        private async Task<bool> HasOnvifAsync(string host, int port, CancellationToken token)
        {
            IPAddress? address = NetworkRange.ParseAddress(host);
            return address != null && await OnvifClient.AnswersAsync(address, port, _Options.ConnectTimeoutMs, _SetupTimeoutMs, token).ConfigureAwait(false);
        }

        private async Task<List<Camera>> CamerasAsync(CancellationToken token)
        {
            List<Camera> cameras = new List<Camera>();
            CameraQuery query = new CameraQuery { MaxResults = 1000, Ordering = EnumerationOrderEnum.CreatedAscending };
            EnumerationResult<Camera> page;
            do
            {
                page = await _Database.Cameras.EnumerateAsync(query, token).ConfigureAwait(false);
                cameras.AddRange(page.Objects);
                query.ContinuationToken = page.ContinuationToken;
            }
            while (!page.EndOfResults);

            return cameras;
        }

        private static async Task<HashSet<string>> HostsAsync(Camera camera, Dictionary<string, HashSet<string>> names, CancellationToken token)
        {
            HashSet<string> hosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!String.IsNullOrWhiteSpace(camera.Hostname)) hosts.Add(camera.Hostname.Trim());
            foreach (string? url in new string?[] { camera.MainStreamUrl, camera.SubStreamUrl })
            {
                Uri? parsed;
                if (url != null && Uri.TryCreate(url, UriKind.Absolute, out parsed) && !String.IsNullOrEmpty(parsed.Host)) hosts.Add(parsed.Host);
            }

            foreach (string host in hosts.ToList())
            {
                if (NetworkRange.ParseAddress(host) != null) continue;
                HashSet<string>? addresses;
                if (!names.TryGetValue(host, out addresses))
                {
                    addresses = await ResolveAsync(host, token).ConfigureAwait(false);
                    names[host] = addresses;
                }

                hosts.UnionWith(addresses);
            }

            return hosts;
        }

        private static async Task<HashSet<string>> ResolveAsync(string host, CancellationToken token)
        {
            using (CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                limit.CancelAfter(_ResolveLimit);
                try
                {
                    IPAddress[] addresses = await Dns.GetHostAddressesAsync(host, AddressFamily.InterNetwork, limit.Token).ConfigureAwait(false);
                    return new HashSet<string>(addresses.Select(a => a.ToString()), StringComparer.Ordinal);
                }
                catch (Exception ex) when (ex is SocketException || ex is ArgumentException || (ex is OperationCanceledException && !token.IsCancellationRequested))
                {
                    return new HashSet<string>(StringComparer.Ordinal);
                }
            }
        }

        private static bool SameOrUnknown(string? left, string? right)
        {
            return left == null || right == null || left == right;
        }

        private static bool HasStream(Camera camera)
        {
            return !String.IsNullOrWhiteSpace(camera.MainStreamUrl) || !String.IsNullOrWhiteSpace(camera.SubStreamUrl);
        }

        private string? Describe(DiscoverySettings settings, List<NetworkRange> networks)
        {
            if (!settings.Enable) return "Discovery is turned off in settings.";
            if (networks.Count < 1) return "Wink cannot tell which network the cameras are on. Open Wink at the address of its computer, such as http://192.168.1.10:8801, or enter the network, such as 192.168.1.0/24.";
            return _Problem;
        }

        #endregion
    }
}

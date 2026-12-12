namespace Wink.Core.Cameras
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Net.NetworkInformation;
    using System.Net.Sockets;
    using System.Text.Json;
    using SyslogLogging;
    using Wink.Core.Serialization;
    using Wink.Core.Settings;

    /// <summary>
    /// Decides which networks discovery searches: the configured ones, the networks of this machine, the home networks that
    /// people open Wink on, and the networks of cameras that Wink already has. Inside a container the last two are often the only
    /// clues. Learned networks are kept in a small file. Safe for concurrent use.
    /// </summary>
    public class DiscoveryNetworks
    {
        #region Public-Members

        /// <summary>
        /// Most networks that are learned from requests.
        /// </summary>
        public const int MaxLearned = 4;

        #endregion

        #region Private-Members

        private const int _LearnedPrefix = 24;
        private const int _MinInterfacePrefix = 22;
        private const int _MaxInterfacePrefix = 30;
        private const int _MaxConsidered = 512;
        private const int _MaxValueLength = 256;
        private const int _MaxFileBytes = 4096;
        private const int _MaxCameraNetworks = 8;

        // Docker Desktop's own network between its virtual machine and the computer.
        private static readonly IPNetwork _DockerDesktop = IPNetwork.Parse("192.168.65.0/24");

        private readonly Func<WinkSettings> _Settings;
        private readonly DiscoveryOptions _Options;
        private readonly object _Lock = new object();
        private readonly HashSet<string> _Considered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<NetworkRange> _Learned = new List<NetworkRange>();
        private readonly List<NetworkRange> _Remembered = new List<NetworkRange>();
        private readonly string? _File;
        private readonly LoggingModule _Logging;
        private List<NetworkRange> _Cameras = new List<NetworkRange>();

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="settings">Current settings.</param>
        /// <param name="options">Options.</param>
        /// <param name="logging">Log.</param>
        /// <param name="file">File that keeps learned networks, or null to keep them only in memory.</param>
        public DiscoveryNetworks(Func<WinkSettings> settings, DiscoveryOptions options, LoggingModule logging, string? file = null)
        {
            _Logging = logging ?? throw new ArgumentNullException(nameof(logging));
            _File = file;
            _Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _Options = options ?? throw new ArgumentNullException(nameof(options));
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Networks to search now, without repeats.
        /// </summary>
        /// <returns>Networks: configured, then this machine's, then learned, then those of known cameras.</returns>
        public List<NetworkRange> Current()
        {
            DiscoverySettings settings = _Settings().Discovery;
            List<NetworkRange> all = new List<NetworkRange>();
            foreach (string subnet in settings.Subnets)
            {
                NetworkRange? network = NetworkRange.TryParse(subnet);
                if (network != null) all.Add(network);
            }

            foreach (IPNetwork network in Interfaces())
            {
                // Docker gives its own networks a /16 or a /20, so they are left out here.
                if (network.PrefixLength < _MinInterfacePrefix || network.PrefixLength > _MaxInterfacePrefix) continue;
                if (NetworkRange.IsPrivate(network.BaseAddress) && !_DockerDesktop.Contains(network.BaseAddress)) all.Add(NetworkRange.Parse(network.ToString()));
            }

            if (settings.LearnFromRequests)
            {
                lock (_Lock)
                {
                    all.AddRange(_Learned);
                    all.AddRange(_Remembered);
                }
            }

            lock (_Lock)
            {
                all.AddRange(_Cameras);
            }

            List<NetworkRange> result = new List<NetworkRange>();
            foreach (NetworkRange network in all)
            {
                if (result.Any(r => r.Contains(network))) continue;
                result.RemoveAll(network.Contains);
                result.Add(network);
            }

            return result;
        }

        /// <summary>
        /// Read the networks that were learned before the last restart. A missing or damaged file is the same as an empty one.
        /// </summary>
        public void Load()
        {
            if (_File == null) return;
            List<string>? stored = null;
            try
            {
                FileInfo file = new FileInfo(_File);
                if (!file.Exists || file.Length < 2 || file.Length > _MaxFileBytes) return;
                stored = WinkSerializer.Deserialize<List<string>>(File.ReadAllText(_File));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is JsonException)
            {
                _Logging.Warn("[Discovery] could not read " + _File + ", so Wink learns the home network again: " + ex.Message);
            }

            foreach (string text in stored ?? new List<string>())
            {
                NetworkRange? network = NetworkRange.TryParse(text);
                if (network == null || network.Prefix != _LearnedPrefix) continue;
                IPAddress address = network.Addresses()[0];
                if (!NetworkRange.IsPrivate(address) || _DockerDesktop.Contains(address) || Interfaces().Any(own => own.Contains(address))) continue;
                lock (_Lock)
                {
                    if (_Learned.Count + _Remembered.Count < MaxLearned && !_Learned.Concat(_Remembered).Any(known => known.Contains(network))) _Remembered.Add(network);
                }
            }
        }

        /// <summary>
        /// Also search around the cameras that Wink already has, because new cameras usually join the same network.
        /// </summary>
        /// <param name="addresses">Addresses of known cameras. Those that are not private are ignored.</param>
        public void SetCameras(IEnumerable<IPAddress> addresses)
        {
            if (addresses == null) throw new ArgumentNullException(nameof(addresses));
            List<NetworkRange> networks = addresses.Where(NetworkRange.IsPrivate).Select(a => NetworkRange.Parse(a + "/" + _LearnedPrefix))
                .DistinctBy(n => n.ToString()).Take(_MaxCameraNetworks).ToList();
            lock (_Lock)
            {
                _Cameras = networks;
            }
        }

        /// <summary>
        /// Learn the home network from the addresses in a request. Call this only for requests of people who are signed in.
        /// </summary>
        /// <param name="addressesOrHostHeaders">Host header, X-Forwarded-For header, and source address, in any order. Ports and lists are accepted.</param>
        /// <returns>True when there is a new network to search.</returns>
        public bool LearnFrom(params string?[] addressesOrHostHeaders)
        {
            if (addressesOrHostHeaders == null || !_Settings().Discovery.LearnFromRequests) return false;

            bool added = false;
            foreach (string? value in addressesOrHostHeaders)
            {
                if (String.IsNullOrWhiteSpace(value) || value.Length > _MaxValueLength) continue;
                lock (_Lock)
                {
                    // Every request comes through here, and almost all of them repeat a known value.
                    if (_Learned.Count >= MaxLearned || _Considered.Contains(value)) continue;
                    if (_Considered.Count >= _MaxConsidered) _Considered.Clear();
                    _Considered.Add(value);
                }

                foreach (string part in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    IPAddress? address = AddressOf(part);
                    if (address != null && Learn(address)) added = true;
                }
            }

            return added;
        }

        /// <summary>
        /// Consider every request value again, because interfaces or settings may have changed. Learned networks are kept.
        /// </summary>
        public void Refresh()
        {
            lock (_Lock)
            {
                _Considered.Clear();
            }
        }

        #endregion

        #region Private-Methods

        private bool Learn(IPAddress address)
        {
            if (!NetworkRange.IsPrivate(address) || _DockerDesktop.Contains(address)) return false;
            if (Interfaces().Any(network => network.Contains(address))) return false;
            NetworkRange learned = NetworkRange.Parse(address + "/" + _LearnedPrefix);
            lock (_Lock)
            {
                // A network from the file that is still in use must not make room for another one.
                if (_Remembered.RemoveAll(network => network.Contains(learned)) > 0)
                {
                    _Learned.Add(learned);
                    return false;
                }

                if (_Learned.Any(network => network.Contains(learned))) return false;
            }

            if (_Settings().Discovery.Subnets.Select(NetworkRange.TryParse).Any(network => network != null && network.Contains(learned))) return false;
            lock (_Lock)
            {
                if (_Learned.Count >= MaxLearned || _Learned.Any(network => network.Contains(learned))) return false;
                if (_Learned.Count + _Remembered.Count >= MaxLearned) _Remembered.RemoveAt(0);
                _Learned.Add(learned);
                Save();
                return true;
            }
        }

        private void Save()
        {
            if (_File == null) return;
            try
            {
                string temporary = _File + ".tmp";
                File.WriteAllText(temporary, WinkSerializer.Serialize(_Learned.Concat(_Remembered).Select(n => n.ToString()).ToList(), true));
                File.Move(temporary, _File, true);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                _Logging.Warn("[Discovery] could not save the learned networks to " + _File + ": " + ex.Message);
            }
        }

        private static IPAddress? AddressOf(string value)
        {
            // 192.168.1.10, 192.168.1.10:8800, [::ffff:192.168.1.10]:8800, or ::ffff:192.168.1.10
            IPAddress? address = NetworkRange.ParseAddress(value);
            if (address != null) return address;
            int colon = value.LastIndexOf(':');
            return colon < 1 ? null : NetworkRange.ParseAddress(value.Substring(0, colon));
        }

        private List<IPNetwork> Interfaces()
        {
            if (_Options.InterfaceNetworks != null) return _Options.InterfaceNetworks;
            try
            {
                return NetworkInterface.GetAllNetworkInterfaces()
                    .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                    .SelectMany(n => n.GetIPProperties().UnicastAddresses)
                    .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork && a.PrefixLength > 0)
                    .Select(a => NetworkOf(a.Address, a.PrefixLength))
                    .ToList();
            }
            catch (NetworkInformationException)
            {
                return new List<IPNetwork>();
            }
        }

        private static IPNetwork NetworkOf(IPAddress address, int prefix)
        {
            byte[] bytes = address.GetAddressBytes();
            for (int i = 0; i < bytes.Length; i++)
            {
                int bits = Math.Clamp(prefix - (i * 8), 0, 8);
                bytes[i] = (byte)(bytes[i] & (0xFF << (8 - bits)));
            }

            return new IPNetwork(new IPAddress(bytes), prefix);
        }

        #endregion
    }
}

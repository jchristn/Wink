namespace Wink.Core.Cameras
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Net;
    using System.Net.Sockets;

    /// <summary>
    /// An IPv4 network that Wink may search, such as 192.168.1.0/24. Only private, carrier, link-local, and loopback
    /// addresses are allowed, so a typing mistake cannot make Wink scan the internet. Instances do not change.
    /// </summary>
    public sealed class NetworkRange
    {
        #region Public-Members

        /// <summary>
        /// Shortest prefix that may be searched. A /20 holds 4094 addresses.
        /// </summary>
        public const int MinimumPrefix = 20;

        /// <summary>
        /// Prefix length, 20 to 32.
        /// </summary>
        public int Prefix { get; }

        #endregion

        #region Private-Members

        private static readonly string[] _Allowed = new string[] { "10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16", "100.64.0.0/10", "169.254.0.0/16", "127.0.0.0/8" };

        private readonly uint _First;
        private readonly uint _Last;

        #endregion

        #region Constructors-and-Factories

        private NetworkRange(uint address, int prefix)
        {
            uint mask = Mask(prefix);
            Prefix = prefix;
            _First = address & mask;
            _Last = _First | ~mask;
        }

        /// <summary>
        /// Read a network in CIDR form. A single address means a /32.
        /// </summary>
        /// <param name="value">Network, such as 192.168.1.0/24.</param>
        /// <returns>Network.</returns>
        /// <exception cref="ArgumentException">Thrown when the text is not a network, is not private, or is larger than a /20.</exception>
        public static NetworkRange Parse(string? value)
        {
            string text = (value ?? String.Empty).Trim();
            string[] parts = text.Split('/');
            IPAddress? address = ParseAddress(parts[0]);
            int prefix = 32;
            if (address == null || parts.Length > 2 || (parts.Length == 2 && (!Int32.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out prefix) || prefix > 32)))
                throw new ArgumentException("'" + text + "' is not a network. Write it like 192.168.1.0/24.");
            if (prefix < MinimumPrefix) throw new ArgumentException("'" + text + "' is too large. Use /" + MinimumPrefix + " or a smaller network, such as 192.168.1.0/24.");
            if (!IsAllowed(address)) throw new ArgumentException("'" + text + "' is not a home network. Wink searches only private addresses, such as 192.168.1.0/24.");
            return new NetworkRange(ToNumber(address), prefix);
        }

        /// <summary>
        /// Read a network in CIDR form, with the same rules as <see cref="Parse"/>.
        /// </summary>
        /// <param name="value">Network.</param>
        /// <returns>Network, or null when the text is not a network that Wink may search.</returns>
        public static NetworkRange? TryParse(string? value)
        {
            try
            {
                return Parse(value);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Read a dotted IPv4 address. Short forms such as "10" or "192.168.1" are refused, and an IPv4 address written as IPv6 is converted.
        /// </summary>
        /// <param name="value">Address.</param>
        /// <returns>Address, or null when the text is something else.</returns>
        public static IPAddress? ParseAddress(string? value)
        {
            string text = (value ?? String.Empty).Trim().Trim('[', ']');
            IPAddress? address;
            if (text.Count(c => c == '.') != 3 || !IPAddress.TryParse(text, out address)) return null;
            if (address.IsIPv4MappedToIPv6) return address.MapToIPv4();
            return address.AddressFamily == AddressFamily.InterNetwork ? address : null;
        }

        /// <summary>
        /// Whether an address belongs to a private network (10.0.0.0/8, 172.16.0.0/12, or 192.168.0.0/16).
        /// </summary>
        /// <param name="address">Address.</param>
        /// <returns>True for a private address.</returns>
        public static bool IsPrivate(IPAddress address)
        {
            if (address == null) throw new ArgumentNullException(nameof(address));
            return _Allowed.Take(3).Any(network => InNetwork(address, network));
        }

        /// <summary>
        /// Whether an address is in this network.
        /// </summary>
        /// <param name="address">Address.</param>
        /// <returns>True when it is.</returns>
        public bool Contains(IPAddress address)
        {
            if (address == null) throw new ArgumentNullException(nameof(address));
            if (address.AddressFamily != AddressFamily.InterNetwork) return false;
            uint number = ToNumber(address);
            return number >= _First && number <= _Last;
        }

        /// <summary>
        /// Whether another network lies completely in this one.
        /// </summary>
        /// <param name="other">Network.</param>
        /// <returns>True when it does.</returns>
        public bool Contains(NetworkRange other)
        {
            if (other == null) throw new ArgumentNullException(nameof(other));
            return other._First >= _First && other._Last <= _Last;
        }

        /// <summary>
        /// Addresses that a device can have: everything except the network and broadcast addresses.
        /// </summary>
        /// <returns>Addresses in ascending order, never more than 4094.</returns>
        public List<IPAddress> Addresses()
        {
            bool tiny = Prefix >= 31;
            List<IPAddress> addresses = new List<IPAddress>();
            for (long number = tiny ? _First : _First + 1L; number <= (tiny ? _Last : _Last - 1L); number++)
            {
                addresses.Add(ToAddress((uint)number));
            }

            return addresses;
        }

        /// <summary>
        /// Network in CIDR form.
        /// </summary>
        /// <returns>Text such as 192.168.1.0/24.</returns>
        public override string ToString()
        {
            return ToAddress(_First) + "/" + Prefix.ToString(CultureInfo.InvariantCulture);
        }

        #endregion

        #region Private-Methods

        private static bool IsAllowed(IPAddress address)
        {
            return _Allowed.Any(network => InNetwork(address, network));
        }

        private static bool InNetwork(IPAddress address, string network)
        {
            return address.AddressFamily == AddressFamily.InterNetwork && IPNetwork.Parse(network).Contains(address);
        }

        private static uint Mask(int prefix)
        {
            return prefix == 0 ? 0 : UInt32.MaxValue << (32 - prefix);
        }

        private static uint ToNumber(IPAddress address)
        {
            byte[] bytes = address.GetAddressBytes();
            return ((uint)bytes[0] << 24) | ((uint)bytes[1] << 16) | ((uint)bytes[2] << 8) | bytes[3];
        }

        private static IPAddress ToAddress(uint number)
        {
            return new IPAddress(new byte[] { (byte)(number >> 24), (byte)(number >> 16), (byte)(number >> 8), (byte)number });
        }

        #endregion
    }
}

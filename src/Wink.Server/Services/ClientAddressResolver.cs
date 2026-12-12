namespace Wink.Server.Services
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net;
    using System.Net.Sockets;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Finds the address of the visitor behind the dashboard's web server and other proxies. Sign-in limits and the audit log
    /// need it: otherwise everyone seems to have the address of the proxy. X-Forwarded-For is believed only when it comes
    /// from a proxy that is named as trusted, because any visitor can send it.
    /// </summary>
    public class ClientAddressResolver
    {
        #region Public-Members

        /// <summary>
        /// Environment variable with the host names or addresses of trusted proxies, separated with commas.
        /// </summary>
        public const string TrustedProxiesVariable = "WINK_TRUSTED_PROXIES";

        #endregion

        #region Private-Members

        private static readonly TimeSpan _Lifetime = TimeSpan.FromSeconds(30);

        private readonly string[] _Proxies;
        private readonly SemaphoreSlim _Lock = new SemaphoreSlim(1, 1);
        private HashSet<string> _Trusted = new HashSet<string>(StringComparer.Ordinal);
        private DateTime _ResolvedUtc = DateTime.MinValue;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="proxies">Host names or addresses of trusted proxies, separated with commas. Null trusts none.</param>
        public ClientAddressResolver(string? proxies)
        {
            _Proxies = (proxies ?? String.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Find the address of the visitor.
        /// </summary>
        /// <param name="peer">Address that the connection came from.</param>
        /// <param name="forwardedFor">X-Forwarded-For header. Each proxy adds the address it was called from at the end.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Address.</returns>
        public async Task<string?> ResolveAsync(string? peer, string? forwardedFor, CancellationToken token = default)
        {
            if (_Proxies.Length < 1 || String.IsNullOrWhiteSpace(peer) || String.IsNullOrWhiteSpace(forwardedFor)) return peer;

            HashSet<string> trusted = await TrustedAsync(token).ConfigureAwait(false);
            string current = Normalize(peer) ?? peer;
            foreach (string part in forwardedFor.Split(',', StringSplitOptions.TrimEntries).Reverse())
            {
                if (!trusted.Contains(current)) break;
                string? next = Normalize(part);
                if (next == null) break;
                current = next;
            }

            return current;
        }

        #endregion

        #region Private-Methods

        private static string? Normalize(string value)
        {
            IPAddress? address;
            if (!IPAddress.TryParse(value, out address)) return null;
            return (address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address).ToString();
        }

        private async Task<HashSet<string>> TrustedAsync(CancellationToken token)
        {
            if (DateTime.UtcNow - _ResolvedUtc < _Lifetime) return _Trusted;

            await _Lock.WaitAsync(token).ConfigureAwait(false);
            try
            {
                if (DateTime.UtcNow - _ResolvedUtc < _Lifetime) return _Trusted;

                HashSet<string> trusted = new HashSet<string>(StringComparer.Ordinal);
                foreach (string proxy in _Proxies)
                {
                    try
                    {
                        foreach (IPAddress address in await Dns.GetHostAddressesAsync(proxy, token).ConfigureAwait(false)) trusted.Add(Normalize(address.ToString())!);
                    }
                    catch (SocketException)
                    {
                        // That proxy is not running.
                    }
                }

                _Trusted = trusted;
                _ResolvedUtc = DateTime.UtcNow;
                return trusted;
            }
            finally
            {
                _Lock.Release();
            }
        }

        #endregion
    }
}

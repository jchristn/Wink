namespace Wink.Relay.Core.Security
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Security.Cryptography;
    using System.Text;

    /// <summary>
    /// The signature scheme of signed requests. The canonical request is
    /// METHOD, PATH, CANONICAL_QUERY, x-date, x-nonce, and the lowercase hexadecimal SHA-256 of the body, joined with "\n".
    /// The signature is the HMAC-SHA256 of the canonical request with the UTF-8 secret key as the key, in base64url without
    /// padding. The canonical query decodes every name and value, encodes them again per RFC 3986, and sorts by name and then
    /// value. Thread safety: safe for concurrent use.
    /// </summary>
    public static class RequestSignature
    {
        #region Public-Methods

        /// <summary>
        /// Build the canonical request.
        /// </summary>
        /// <param name="method">HTTP method.</param>
        /// <param name="path">Path as sent, without the query.</param>
        /// <param name="query">Query string as sent, with or without the leading question mark. Null or empty for none.</param>
        /// <param name="date">The x-date header.</param>
        /// <param name="nonce">The x-nonce header.</param>
        /// <param name="body">Body bytes; null or empty for none.</param>
        /// <returns>Canonical request.</returns>
        /// <exception cref="ArgumentNullException">Thrown when method or path is null or empty.</exception>
        public static string Canonicalize(string method, string path, string? query, string date, string nonce, byte[]? body)
        {
            if (String.IsNullOrWhiteSpace(method)) throw new ArgumentNullException(nameof(method));
            if (String.IsNullOrEmpty(path)) throw new ArgumentNullException(nameof(path));
            return method.ToUpperInvariant() + "\n" + path + "\n" + CanonicalQuery(query) + "\n" + (date ?? String.Empty) + "\n" + (nonce ?? String.Empty) + "\n" + BodyHash(body);
        }

        /// <summary>
        /// Sign a canonical request.
        /// </summary>
        /// <param name="secretKey">Secret key.</param>
        /// <param name="canonical">Canonical request.</param>
        /// <returns>Signature in base64url without padding.</returns>
        /// <exception cref="ArgumentNullException">Thrown when an argument is null or empty.</exception>
        public static string Sign(string secretKey, string canonical)
        {
            if (String.IsNullOrEmpty(secretKey)) throw new ArgumentNullException(nameof(secretKey));
            if (canonical == null) throw new ArgumentNullException(nameof(canonical));
            byte[] mac = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secretKey), Encoding.UTF8.GetBytes(canonical));
            return ToBase64Url(mac);
        }

        /// <summary>
        /// Compare a presented signature with the expected one in constant time.
        /// </summary>
        /// <param name="expected">Expected signature.</param>
        /// <param name="presented">Presented signature.</param>
        /// <returns>True when they match.</returns>
        public static bool Matches(string expected, string? presented)
        {
            if (String.IsNullOrEmpty(expected) || String.IsNullOrEmpty(presented)) return false;
            byte[] a = Encoding.ASCII.GetBytes(expected);
            byte[] b = Encoding.ASCII.GetBytes(presented.Trim());
            return a.Length == b.Length && CryptographicOperations.FixedTimeEquals(a, b);
        }

        /// <summary>
        /// The canonical form of a query string.
        /// </summary>
        /// <param name="query">Query string, with or without the leading question mark.</param>
        /// <returns>Canonical query, or an empty string.</returns>
        public static string CanonicalQuery(string? query)
        {
            if (String.IsNullOrEmpty(query)) return String.Empty;
            string raw = query.StartsWith('?') ? query.Substring(1) : query;
            List<string[]> pairs = new List<string[]>();
            foreach (string part in raw.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                int equals = part.IndexOf('=');
                string name = equals < 0 ? part : part.Substring(0, equals);
                string value = equals < 0 ? String.Empty : part.Substring(equals + 1);
                pairs.Add(new string[] { Encode(Decode(name)), Encode(Decode(value)) });
            }

            return String.Join("&", pairs.OrderBy(p => p[0], StringComparer.Ordinal).ThenBy(p => p[1], StringComparer.Ordinal).Select(p => p[0] + "=" + p[1]));
        }

        /// <summary>
        /// Lowercase hexadecimal SHA-256 of a body.
        /// </summary>
        /// <param name="body">Body bytes; null for none.</param>
        /// <returns>Hash.</returns>
        public static string BodyHash(byte[]? body)
        {
            return Convert.ToHexString(SHA256.HashData(body ?? Array.Empty<byte>())).ToLowerInvariant();
        }

        #endregion

        #region Private-Methods

        private static string Decode(string value)
        {
            try
            {
                return Uri.UnescapeDataString(value.Replace('+', ' '));
            }
            catch (UriFormatException)
            {
                return value;
            }
        }

        private static string Encode(string value)
        {
            return Uri.EscapeDataString(value);
        }

        private static string ToBase64Url(byte[] bytes)
        {
            return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        #endregion
    }
}

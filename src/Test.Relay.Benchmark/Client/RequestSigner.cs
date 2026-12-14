namespace Test.Relay.Benchmark.Client
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Security.Cryptography;
    using System.Text;

    /// <summary>
    /// The relay's documented request signature, written here from the documentation rather than taken from the SDK, so the
    /// benchmark also checks that the documented scheme works. The canonical request is METHOD, PATH, CANONICAL_QUERY,
    /// x-date, x-nonce, and the lowercase hexadecimal SHA-256 of the body, joined with "\n". The signature is the
    /// HMAC-SHA256 of it with the UTF-8 secret key, in base64url without padding.
    /// </summary>
    public static class RequestSigner
    {
        #region Public-Methods

        /// <summary>
        /// Build the canonical request.
        /// </summary>
        /// <param name="method">HTTP method.</param>
        /// <param name="path">Path without the query.</param>
        /// <param name="query">Query string without the question mark, or empty.</param>
        /// <param name="date">x-date.</param>
        /// <param name="nonce">x-nonce.</param>
        /// <param name="body">Body bytes.</param>
        /// <returns>Canonical request.</returns>
        public static string Canonicalize(string method, string path, string query, string date, string nonce, byte[] body)
        {
            return method.ToUpperInvariant() + "\n" + path + "\n" + CanonicalQuery(query) + "\n" + date + "\n" + nonce + "\n" + BodyHash(body);
        }

        /// <summary>
        /// Sign a canonical request.
        /// </summary>
        /// <param name="secretKey">Secret key.</param>
        /// <param name="canonical">Canonical request.</param>
        /// <returns>Signature in base64url without padding.</returns>
        public static string Sign(string secretKey, string canonical)
        {
            byte[] mac = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secretKey), Encoding.UTF8.GetBytes(canonical));
            return Base64Url(mac);
        }

        /// <summary>
        /// A new nonce: 16 random bytes in base64url.
        /// </summary>
        /// <returns>Nonce.</returns>
        public static string NewNonce()
        {
            return Base64Url(RandomNumberGenerator.GetBytes(16));
        }

        /// <summary>
        /// An RFC 3339 UTC time as x-date expects it.
        /// </summary>
        /// <param name="utc">Time in UTC.</param>
        /// <returns>Formatted time.</returns>
        public static string FormatDate(DateTime utc)
        {
            return utc.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Lowercase hexadecimal SHA-256 of a body.
        /// </summary>
        /// <param name="body">Body bytes.</param>
        /// <returns>Hash.</returns>
        public static string BodyHash(byte[] body)
        {
            return Convert.ToHexString(SHA256.HashData(body)).ToLowerInvariant();
        }

        /// <summary>
        /// The canonical query: every name and value decoded, encoded again per RFC 3986, and sorted by name and then value.
        /// </summary>
        /// <param name="query">Query string without the question mark, or empty.</param>
        /// <returns>Canonical query.</returns>
        public static string CanonicalQuery(string query)
        {
            if (String.IsNullOrEmpty(query)) return String.Empty;
            List<KeyValuePair<string, string>> pairs = new List<KeyValuePair<string, string>>();
            foreach (string part in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                int equals = part.IndexOf('=');
                string name = equals < 0 ? part : part.Substring(0, equals);
                string value = equals < 0 ? String.Empty : part.Substring(equals + 1);
                pairs.Add(new KeyValuePair<string, string>(Uri.EscapeDataString(Uri.UnescapeDataString(name.Replace('+', ' '))), Uri.EscapeDataString(Uri.UnescapeDataString(value.Replace('+', ' ')))));
            }

            return String.Join("&", pairs.OrderBy(p => p.Key, StringComparer.Ordinal).ThenBy(p => p.Value, StringComparer.Ordinal).Select(p => p.Key + "=" + p.Value));
        }

        /// <summary>
        /// Base64url without padding.
        /// </summary>
        /// <param name="bytes">Bytes.</param>
        /// <returns>Encoded text.</returns>
        public static string Base64Url(byte[] bytes)
        {
            return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        #endregion
    }
}

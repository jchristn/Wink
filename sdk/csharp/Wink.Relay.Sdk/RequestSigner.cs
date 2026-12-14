namespace Wink.Relay.Sdk
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Security.Cryptography;
    using System.Text;

    /// <summary>
    /// Signs relay requests. The canonical request is six lines joined with "\n": the method in upper case, the path as sent,
    /// the canonical query, x-date, x-nonce, and the lowercase hexadecimal SHA-256 of the body (of nothing when there is no
    /// body). The canonical query decodes each name and value ('+' is a space), encodes them again with RFC 3986 percent
    /// encoding, sorts the pairs by name and then by value (ordinal), and joins them as name=value with "&amp;". The signature
    /// is HMAC-SHA256 over the UTF-8 canonical request, keyed with the UTF-8 secret key, in base64url without padding.
    /// </summary>
    public static class RequestSigner
    {
        #region Public-Members

        /// <summary>
        /// Header with the access key.
        /// </summary>
        public const string AccessKeyHeader = "x-access-key";

        /// <summary>
        /// Header with the time of signing.
        /// </summary>
        public const string DateHeader = "x-date";

        /// <summary>
        /// Header with the nonce.
        /// </summary>
        public const string NonceHeader = "x-nonce";

        /// <summary>
        /// Header with the signature.
        /// </summary>
        public const string SignatureHeader = "x-signature";

        #endregion

        #region Public-Methods

        /// <summary>
        /// Sign a request now with a new nonce.
        /// </summary>
        /// <param name="accessKey">Access key.</param>
        /// <param name="secretKey">Secret key.</param>
        /// <param name="method">HTTP method.</param>
        /// <param name="path">Path as sent, without the query.</param>
        /// <param name="query">Query string without '?', or null.</param>
        /// <param name="body">Body bytes, or null.</param>
        /// <returns>Headers to send.</returns>
        /// <exception cref="ArgumentNullException">Thrown when a key, the method, or the path is missing.</exception>
        public static SignedHeaders Sign(string accessKey, string secretKey, string method, string path, string? query, byte[]? body)
        {
            if (String.IsNullOrEmpty(accessKey)) throw new ArgumentNullException(nameof(accessKey));
            return Sign(accessKey, secretKey, method, path, query, body, DateTime.UtcNow, NewNonce());
        }

        /// <summary>
        /// Sign a request with a given time and nonce. For tests.
        /// </summary>
        /// <param name="accessKey">Access key.</param>
        /// <param name="secretKey">Secret key.</param>
        /// <param name="method">HTTP method.</param>
        /// <param name="path">Path as sent, without the query.</param>
        /// <param name="query">Query string without '?', or null.</param>
        /// <param name="body">Body bytes, or null.</param>
        /// <param name="whenUtc">Time of signing.</param>
        /// <param name="nonce">Nonce.</param>
        /// <returns>Headers to send.</returns>
        /// <exception cref="ArgumentNullException">Thrown when a key, the method, the path, or the nonce is missing.</exception>
        public static SignedHeaders Sign(string accessKey, string secretKey, string method, string path, string? query, byte[]? body, DateTime whenUtc, string nonce)
        {
            if (String.IsNullOrEmpty(accessKey)) throw new ArgumentNullException(nameof(accessKey));
            if (String.IsNullOrEmpty(secretKey)) throw new ArgumentNullException(nameof(secretKey));
            if (String.IsNullOrEmpty(nonce)) throw new ArgumentNullException(nameof(nonce));
            string date = FormatDate(whenUtc);
            string canonical = Canonicalize(method, path, query, date, nonce, body);
            return new SignedHeaders { AccessKey = accessKey, Date = date, Nonce = nonce, Signature = Signature(secretKey, canonical) };
        }

        /// <summary>
        /// Build the canonical request.
        /// </summary>
        /// <param name="method">HTTP method.</param>
        /// <param name="path">Path as sent, without the query.</param>
        /// <param name="query">Query string, or null.</param>
        /// <param name="date">Value of x-date.</param>
        /// <param name="nonce">Value of x-nonce.</param>
        /// <param name="body">Body bytes, or null.</param>
        /// <returns>Canonical request.</returns>
        /// <exception cref="ArgumentNullException">Thrown when the method or path is missing.</exception>
        public static string Canonicalize(string method, string path, string? query, string date, string nonce, byte[]? body)
        {
            if (String.IsNullOrWhiteSpace(method)) throw new ArgumentNullException(nameof(method));
            if (String.IsNullOrEmpty(path)) throw new ArgumentNullException(nameof(path));
            return method.ToUpperInvariant() + "\n" + path + "\n" + CanonicalQuery(query) + "\n" + date + "\n" + nonce + "\n" + BodyHash(body);
        }

        /// <summary>
        /// HMAC-SHA256 of a canonical request, in base64url without padding.
        /// </summary>
        /// <param name="secretKey">Secret key.</param>
        /// <param name="canonical">Canonical request.</param>
        /// <returns>Signature.</returns>
        /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
        public static string Signature(string secretKey, string canonical)
        {
            if (String.IsNullOrEmpty(secretKey)) throw new ArgumentNullException(nameof(secretKey));
            if (canonical == null) throw new ArgumentNullException(nameof(canonical));
            using (HMACSHA256 hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secretKey)))
            {
                return ToBase64Url(hmac.ComputeHash(Encoding.UTF8.GetBytes(canonical)));
            }
        }

        /// <summary>
        /// Canonical form of a query string.
        /// </summary>
        /// <param name="query">Query string with or without '?', or null.</param>
        /// <returns>Canonical query; empty when there is none.</returns>
        public static string CanonicalQuery(string? query)
        {
            if (String.IsNullOrEmpty(query)) return String.Empty;
            string raw = query!.StartsWith("?", StringComparison.Ordinal) ? query.Substring(1) : query;
            List<string[]> pairs = new List<string[]>();
            foreach (string part in raw.Split(new char[] { '&' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int equals = part.IndexOf('=');
                string name = equals < 0 ? part : part.Substring(0, equals);
                string value = equals < 0 ? String.Empty : part.Substring(equals + 1);
                pairs.Add(new string[] { Uri.EscapeDataString(Decode(name)), Uri.EscapeDataString(Decode(value)) });
            }

            return String.Join("&", pairs.OrderBy(p => p[0], StringComparer.Ordinal).ThenBy(p => p[1], StringComparer.Ordinal).Select(p => p[0] + "=" + p[1]));
        }

        /// <summary>
        /// Lowercase hexadecimal SHA-256 of a body.
        /// </summary>
        /// <param name="body">Body bytes, or null for none.</param>
        /// <returns>Hash.</returns>
        public static string BodyHash(byte[]? body)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(body ?? Array.Empty<byte>());
                StringBuilder sb = new StringBuilder(64);
                foreach (byte b in hash) sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }

        /// <summary>
        /// A new nonce: 16 random bytes in base64url.
        /// </summary>
        /// <returns>Nonce.</returns>
        public static string NewNonce()
        {
            byte[] bytes = new byte[16];
            using (RandomNumberGenerator rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(bytes);
            }

            return ToBase64Url(bytes);
        }

        /// <summary>
        /// Format a time for x-date.
        /// </summary>
        /// <param name="whenUtc">Time.</param>
        /// <returns>RFC 3339 time in UTC, such as 2026-12-14T21:14:00Z.</returns>
        public static string FormatDate(DateTime whenUtc)
        {
            return whenUtc.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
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

        private static string ToBase64Url(byte[] bytes)
        {
            return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        #endregion
    }
}

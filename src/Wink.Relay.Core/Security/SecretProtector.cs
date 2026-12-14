namespace Wink.Relay.Core.Security
{
    using System;
    using System.Collections.Concurrent;
    using System.Security.Cryptography;
    using System.Text;

    /// <summary>
    /// Encrypts small secrets with AES-256-GCM and a random nonce. Each purpose has its own derived key, so a value
    /// encrypted for one purpose (a camera password) cannot be presented as another (a session token).
    /// Thread safety: safe for concurrent use.
    /// </summary>
    public class SecretProtector
    {
        #region Private-Members

        private const int _KeyLength = 32;
        private const int _NonceLength = 12;
        private const int _TagLength = 16;

        private readonly byte[] _MasterKey;
        private readonly ConcurrentDictionary<string, byte[]> _Keys = new ConcurrentDictionary<string, byte[]>(StringComparer.Ordinal);

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="base64Key">32 random bytes in base64.</param>
        /// <exception cref="ArgumentException">Thrown when the key is not 32 bytes of base64.</exception>
        public SecretProtector(string base64Key)
        {
            if (String.IsNullOrWhiteSpace(base64Key)) throw new ArgumentNullException(nameof(base64Key));

            byte[] key = new byte[_KeyLength + 1];
            int written;
            if (!Convert.TryFromBase64String(base64Key.Trim(), key, out written) || written != _KeyLength)
                throw new ArgumentException("The encryption key must be 32 bytes in base64. Create one with: openssl rand -base64 32", nameof(base64Key));
            _MasterKey = key.AsSpan(0, _KeyLength).ToArray();
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Create a random key.
        /// </summary>
        /// <returns>32 random bytes in base64.</returns>
        public static string GenerateKey()
        {
            return Convert.ToBase64String(RandomNumberGenerator.GetBytes(_KeyLength));
        }

        /// <summary>
        /// Encrypt a value.
        /// </summary>
        /// <param name="purpose">What the value is for.</param>
        /// <param name="plaintext">Value.</param>
        /// <returns>Encrypted value, safe to use in a URL.</returns>
        public string Protect(string purpose, string plaintext)
        {
            if (plaintext == null) throw new ArgumentNullException(nameof(plaintext));

            byte[] input = Encoding.UTF8.GetBytes(plaintext);
            byte[] output = new byte[_NonceLength + _TagLength + input.Length];
            Span<byte> nonce = output.AsSpan(0, _NonceLength);
            RandomNumberGenerator.Fill(nonce);
            using (AesGcm aes = new AesGcm(KeyFor(purpose), _TagLength))
            {
                aes.Encrypt(nonce, input, output.AsSpan(_NonceLength + _TagLength), output.AsSpan(_NonceLength, _TagLength));
            }

            return Convert.ToBase64String(output).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        /// <summary>
        /// Decrypt a value.
        /// </summary>
        /// <param name="purpose">Purpose given when the value was encrypted.</param>
        /// <param name="value">Encrypted value.</param>
        /// <returns>Plaintext, or null when the value was changed, is malformed, or used another key or purpose.</returns>
        public string? Unprotect(string purpose, string? value)
        {
            if (String.IsNullOrWhiteSpace(value)) return null;

            try
            {
                string base64 = value.Replace('-', '+').Replace('_', '/');
                byte[] input = Convert.FromBase64String(base64.PadRight(base64.Length + ((4 - (base64.Length % 4)) % 4), '='));
                if (input.Length < _NonceLength + _TagLength) return null;

                byte[] output = new byte[input.Length - _NonceLength - _TagLength];
                using (AesGcm aes = new AesGcm(KeyFor(purpose), _TagLength))
                {
                    aes.Decrypt(input.AsSpan(0, _NonceLength), input.AsSpan(_NonceLength + _TagLength), input.AsSpan(_NonceLength, _TagLength), output);
                }

                return Encoding.UTF8.GetString(output);
            }
            catch (FormatException)
            {
                return null;
            }
            catch (CryptographicException)
            {
                return null;
            }
        }

        #endregion

        #region Private-Methods

        private byte[] KeyFor(string purpose)
        {
            if (String.IsNullOrWhiteSpace(purpose)) throw new ArgumentNullException(nameof(purpose));
            return _Keys.GetOrAdd(purpose, p => HKDF.DeriveKey(HashAlgorithmName.SHA256, _MasterKey, _KeyLength, null, Encoding.UTF8.GetBytes("wink-relay:" + p)));
        }

        #endregion
    }
}

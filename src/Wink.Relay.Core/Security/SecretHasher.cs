namespace Wink.Relay.Core.Security
{
    using System;
    using System.Globalization;
    using System.Security.Cryptography;
    using System.Text;

    /// <summary>
    /// Hashes passwords and secret keys, and compares them in constant time.
    /// </summary>
    public static class SecretHasher
    {
        #region Private-Members

        private const int _Iterations = 210000;
        private const int _SaltLength = 16;
        private const int _HashLength = 32;
        private const string _PasswordScheme = "pbkdf2-sha256";
        private const string _Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789";

        private static readonly string _DummyHash = HashPassword("not-a-real-password");

        #endregion

        #region Public-Methods

        /// <summary>
        /// Hash a password with PBKDF2 and a random salt.
        /// </summary>
        /// <param name="password">Password.</param>
        /// <returns>Scheme, iterations, salt, and hash, separated by dollar signs.</returns>
        public static string HashPassword(string password)
        {
            if (String.IsNullOrEmpty(password)) throw new ArgumentNullException(nameof(password));
            byte[] salt = RandomNumberGenerator.GetBytes(_SaltLength);
            byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, _Iterations, HashAlgorithmName.SHA256, _HashLength);
            return _PasswordScheme + "$" + _Iterations.ToString(CultureInfo.InvariantCulture) + "$" + Convert.ToBase64String(salt) + "$" + Convert.ToBase64String(hash);
        }

        /// <summary>
        /// Check a password. Takes the same time when there is no stored hash, so a caller cannot tell whether an account exists.
        /// </summary>
        /// <param name="password">Password.</param>
        /// <param name="stored">Stored hash, or null when there is no such account.</param>
        /// <returns>True when the password matches.</returns>
        public static bool VerifyPassword(string? password, string? stored)
        {
            string[] parts = (stored ?? _DummyHash).Split('$');
            int iterations;
            if (parts.Length != 4 || parts[0] != _PasswordScheme || !Int32.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out iterations)) return false;

            byte[] expected = Convert.FromBase64String(parts[3]);
            byte[] actual = Rfc2898DeriveBytes.Pbkdf2(password ?? String.Empty, Convert.FromBase64String(parts[2]), iterations, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(expected, actual) && stored != null;
        }

        /// <summary>
        /// Hash a generated secret key. These have enough randomness that a slow hash adds nothing.
        /// </summary>
        /// <param name="key">Secret key.</param>
        /// <returns>SHA-256 in hexadecimal.</returns>
        public static string HashKey(string key)
        {
            if (String.IsNullOrEmpty(key)) throw new ArgumentNullException(nameof(key));
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
        }

        /// <summary>
        /// Compare two strings in constant time.
        /// </summary>
        /// <param name="a">First value.</param>
        /// <param name="b">Second value.</param>
        /// <returns>True when both are present and equal.</returns>
        public static bool FixedTimeEquals(string? a, string? b)
        {
            if (String.IsNullOrEmpty(a) || String.IsNullOrEmpty(b)) return false;
            return CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(a)), SHA256.HashData(Encoding.UTF8.GetBytes(b)));
        }

        /// <summary>
        /// Create a random string that is easy to read and type.
        /// </summary>
        /// <param name="length">Length, 8 to 256.</param>
        /// <returns>Random string.</returns>
        public static string GenerateSecret(int length)
        {
            return RandomNumberGenerator.GetString(_Alphabet, Math.Clamp(length, 8, 256));
        }

        #endregion
    }
}

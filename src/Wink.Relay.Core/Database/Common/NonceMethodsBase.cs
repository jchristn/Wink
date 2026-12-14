namespace Wink.Relay.Core.Database.Common
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Wink.Relay.Core.Database.Interfaces;

    /// <summary>
    /// Nonces of signed requests.
    /// </summary>
    public abstract class NonceMethodsBase : INonceMethods
    {
        #region Protected-Members

        /// <summary>
        /// Owning driver.
        /// </summary>
        protected DatabaseDriverBase Driver { get; }

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="driver">Owning driver.</param>
        /// <exception cref="ArgumentNullException">Thrown when driver is null.</exception>
        protected NonceMethodsBase(DatabaseDriverBase driver)
        {
            Driver = driver ?? throw new ArgumentNullException(nameof(driver));
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public async Task<bool> TryAddAsync(string accessKey, string nonce, DateTime expiresUtc, CancellationToken token = default)
        {
            // The primary key on (accesskey, nonce) decides atomically, and writes are serialized.
            int added = await Driver.ExecuteNonQueryAsync("INSERT INTO nonces (accesskey, nonce, expiresutc) VALUES (@accesskey, @nonce, @expires) ON CONFLICT DO NOTHING",
                new Dictionary<string, object?> { { "@accesskey", accessKey }, { "@nonce", nonce }, { "@expires", Driver.ToDbDate(expiresUtc) } }, token).ConfigureAwait(false);
            return added > 0;
        }

        /// <inheritdoc />
        public async Task<int> PruneAsync(DateTime nowUtc, CancellationToken token = default)
        {
            return await Driver.ExecuteNonQueryAsync("DELETE FROM nonces WHERE expiresutc < @now",
                new Dictionary<string, object?> { { "@now", Driver.ToDbDate(nowUtc) } }, token).ConfigureAwait(false);
        }

        #endregion
    }
}

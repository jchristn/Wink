namespace Wink.Relay.Core.Helpers
{
    using System;

    /// <summary>
    /// Creates record identifiers that sort by creation time.
    /// </summary>
    public static class IdGenerator
    {
        #region Private-Members

        private const int _IdLength = 32;

        private static readonly PrettyId.IdGenerator _Generator = new PrettyId.IdGenerator();

        #endregion

        #region Public-Methods

        /// <summary>
        /// Create an identifier.
        /// </summary>
        /// <param name="prefix">Prefix that shows the record type, for example "cam_".</param>
        /// <returns>Identifier, 32 characters long.</returns>
        /// <exception cref="ArgumentNullException">Thrown when prefix is empty.</exception>
        public static string Generate(string prefix)
        {
            if (String.IsNullOrWhiteSpace(prefix)) throw new ArgumentNullException(nameof(prefix));
            return _Generator.GenerateKSortable(prefix, _IdLength);
        }

        #endregion
    }
}

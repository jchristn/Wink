namespace Wink.Relay.Core.Database.Common
{
    using System;
    using System.Text;
    using Wink.Relay.Core.Enums;

    /// <summary>
    /// Position of the last record on a page. Clients see it as an opaque continuation token.
    /// </summary>
    public class PageCursor
    {
        #region Public-Members

        /// <summary>
        /// Ordering the cursor was created with.
        /// </summary>
        public EnumerationOrderEnum Ordering { get; }

        /// <summary>
        /// Identifier of the last record.
        /// </summary>
        public string Id { get; }

        /// <summary>
        /// Sort value of the last record: ticks for a date, or the name.
        /// </summary>
        public string Value { get; }

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="ordering">Ordering.</param>
        /// <param name="id">Identifier of the last record.</param>
        /// <param name="value">Sort value of the last record.</param>
        /// <exception cref="ArgumentNullException">Thrown when id or value is null.</exception>
        public PageCursor(EnumerationOrderEnum ordering, string id, string value)
        {
            Ordering = ordering;
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Value = value ?? throw new ArgumentNullException(nameof(value));
        }

        /// <summary>
        /// Read a continuation token.
        /// </summary>
        /// <param name="token">Token.</param>
        /// <param name="ordering">Ordering of the current query, which must match.</param>
        /// <returns>Cursor.</returns>
        /// <exception cref="ArgumentException">Thrown when the token is malformed or was created with another ordering.</exception>
        public static PageCursor Parse(string token, EnumerationOrderEnum ordering)
        {
            string[] parts;
            try
            {
                parts = Encoding.UTF8.GetString(Convert.FromBase64String(token)).Split('|', 3);
            }
            catch (FormatException)
            {
                throw new ArgumentException("The continuation token is not valid.");
            }

            EnumerationOrderEnum parsed;
            if (parts.Length != 3 || !Enum.TryParse<EnumerationOrderEnum>(parts[0], out parsed)) throw new ArgumentException("The continuation token is not valid.");
            if (parsed != ordering) throw new ArgumentException("The continuation token was created with ordering " + parsed + ". Use the same ordering for every page.");
            return new PageCursor(parsed, parts[1], parts[2]);
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Create a continuation token.
        /// </summary>
        /// <returns>Token.</returns>
        public override string ToString()
        {
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(Ordering + "|" + Id + "|" + Value));
        }

        #endregion
    }
}

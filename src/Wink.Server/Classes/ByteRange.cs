namespace Wink.Server.Classes
{
    using System;
    using System.Globalization;

    /// <summary>
    /// The part of a file that a Range header asks for.
    /// </summary>
    public class ByteRange
    {
        #region Public-Members

        /// <summary>
        /// First byte.
        /// </summary>
        public long Start { get; private set; } = 0;

        /// <summary>
        /// Number of bytes.
        /// </summary>
        public long Length { get; private set; } = 0;

        /// <summary>
        /// Size of the whole file.
        /// </summary>
        public long Total { get; private set; } = 0;

        /// <summary>
        /// True when the answer should have status 206.
        /// </summary>
        public bool IsPartial { get; private set; } = false;

        /// <summary>
        /// False when the range lies outside the file.
        /// </summary>
        public bool IsSatisfiable { get; private set; } = true;

        #endregion

        #region Public-Methods

        /// <summary>
        /// Read a Range header. A header that is missing, malformed, or asks for several ranges means the whole file.
        /// </summary>
        /// <param name="header">Header value.</param>
        /// <param name="total">Size of the file.</param>
        /// <returns>Range.</returns>
        public static ByteRange Parse(string? header, long total)
        {
            ByteRange range = new ByteRange { Length = total, Total = total };
            if (String.IsNullOrWhiteSpace(header) || !header.StartsWith("bytes=", StringComparison.OrdinalIgnoreCase) || header.Contains(',')) return range;

            string[] parts = header.Substring(6).Trim().Split('-');
            long first = -1;
            long last = -1;
            if (parts.Length != 2 || (parts[0].Length > 0 && !TryParse(parts[0], out first)) || (parts[1].Length > 0 && !TryParse(parts[1], out last)) || (first < 0 && last < 0)) return range;

            long start = first >= 0 ? first : Math.Max(0, total - last);
            long end = first >= 0 && last >= 0 ? Math.Min(last, total - 1) : total - 1;
            if (first >= 0 && last >= 0 && last < first) return range;
            if (start >= total || (first < 0 && last == 0))
            {
                range.IsSatisfiable = false;
                return range;
            }

            range.Start = start;
            range.Length = end - start + 1;
            range.IsPartial = true;
            return range;
        }

        /// <summary>
        /// Value for the Content-Range header.
        /// </summary>
        /// <returns>Header value.</returns>
        public string ToHeader()
        {
            return "bytes " + Start.ToString(CultureInfo.InvariantCulture) + "-" + (Start + Length - 1).ToString(CultureInfo.InvariantCulture) + "/" + Total.ToString(CultureInfo.InvariantCulture);
        }

        #endregion

        #region Private-Methods

        private static bool TryParse(string value, out long result)
        {
            return Int64.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out result);
        }

        #endregion
    }
}

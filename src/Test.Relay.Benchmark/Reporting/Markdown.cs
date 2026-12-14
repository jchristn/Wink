namespace Test.Relay.Benchmark.Reporting
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;

    /// <summary>
    /// Small helpers for Markdown output.
    /// </summary>
    public static class Markdown
    {
        /// <summary>
        /// A table.
        /// </summary>
        /// <param name="headers">Column headers.</param>
        /// <param name="rows">Rows of cells.</param>
        /// <returns>Markdown table followed by a blank line.</returns>
        public static string Table(IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<string>> rows)
        {
            StringBuilder text = new StringBuilder();
            text.Append("| ").Append(String.Join(" | ", headers.Select(Cell))).Append(" |\n");
            text.Append('|').Append(String.Join("|", headers.Select(h => "---"))).Append("|\n");
            foreach (IReadOnlyList<string> row in rows) text.Append("| ").Append(String.Join(" | ", row.Select(Cell))).Append(" |\n");
            text.Append('\n');
            return text.ToString();
        }

        /// <summary>
        /// A number with up to three decimals, invariant culture.
        /// </summary>
        /// <param name="value">Value.</param>
        /// <returns>Text.</returns>
        public static string Number(double value)
        {
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// A fraction as a percentage with one decimal.
        /// </summary>
        /// <param name="value">Fraction.</param>
        /// <returns>Text.</returns>
        public static string Percent(double value)
        {
            return (value * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%";
        }

        /// <summary>
        /// An integer, invariant culture.
        /// </summary>
        /// <param name="value">Value.</param>
        /// <returns>Text.</returns>
        public static string Integer(long value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        private static string Cell(string value)
        {
            return (value ?? String.Empty).Replace("|", "\\|").Replace("\n", " ");
        }
    }
}

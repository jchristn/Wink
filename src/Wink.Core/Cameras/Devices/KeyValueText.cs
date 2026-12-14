namespace Wink.Core.Cameras.Devices
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Reads answers written as lines of key=value, as the Dahua and Axis interfaces send.
    /// </summary>
    public static class KeyValueText
    {
        /// <summary>
        /// Parse the lines.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <returns>Values by key. Keys ignore case.</returns>
        public static Dictionary<string, string> Parse(string? text)
        {
            Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (text == null) return values;
            foreach (string line in text.Split('\n'))
            {
                int equals = line.IndexOf('=', StringComparison.Ordinal);
                if (equals < 1) continue;
                values[line.Substring(0, equals).Trim()] = line.Substring(equals + 1).TrimEnd('\r');
            }

            return values;
        }

        /// <summary>
        /// A value, or null when missing or empty.
        /// </summary>
        /// <param name="values">Values.</param>
        /// <param name="key">Key.</param>
        /// <returns>Value.</returns>
        public static string? Get(Dictionary<string, string> values, string key)
        {
            string? value;
            return values.TryGetValue(key, out value) && !String.IsNullOrWhiteSpace(value) ? value.Trim() : null;
        }
    }
}

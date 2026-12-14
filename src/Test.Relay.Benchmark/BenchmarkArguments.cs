namespace Test.Relay.Benchmark
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;

    /// <summary>
    /// The command line: a command word, then "--name value" pairs, where a bare "--flag" means true. Every option read,
    /// including defaults, is recorded in <see cref="Used"/> so that a report can reproduce the run. Options named in
    /// <see cref="SecretOptions"/> are recorded as "(set)" and never written out.
    /// Thread safety: not safe for concurrent use.
    /// </summary>
    public class BenchmarkArguments
    {
        #region Public-Members

        /// <summary>
        /// The command word, lower case. Empty when none was given.
        /// </summary>
        public string Command { get; }

        /// <summary>
        /// The complete command line as given, with secret values replaced.
        /// </summary>
        public string CommandLine { get; }

        /// <summary>
        /// Every option read, with the value used (the default when it was not given).
        /// </summary>
        public SortedDictionary<string, string> Used { get; } = new SortedDictionary<string, string>(StringComparer.Ordinal);

        /// <summary>
        /// Options whose values are never written to a report.
        /// </summary>
        public static readonly HashSet<string> SecretOptions = new HashSet<string>(StringComparer.Ordinal) { "expo-token" };

        #endregion

        #region Private-Members

        private readonly Dictionary<string, string> _Values = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly HashSet<string> _Read = new HashSet<string>(StringComparer.Ordinal);

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Parse a command line.
        /// </summary>
        /// <param name="args">Arguments as passed to Main.</param>
        /// <exception cref="ArgumentNullException">Thrown when args is null.</exception>
        /// <exception cref="UsageException">Thrown when an option is malformed or repeated.</exception>
        public BenchmarkArguments(string[] args)
        {
            ArgumentNullException.ThrowIfNull(args);
            Command = args.Length > 0 && !args[0].StartsWith("--", StringComparison.Ordinal) ? args[0].ToLowerInvariant() : String.Empty;
            int start = Command.Length > 0 ? 1 : 0;
            List<string> shown = new List<string> { "Wink.Relay.Benchmark" };
            if (Command.Length > 0) shown.Add(Command);

            for (int i = start; i < args.Length; i++)
            {
                string arg = args[i];
                if (!arg.StartsWith("--", StringComparison.Ordinal) || arg.Length < 3) throw new UsageException("Unexpected argument '" + arg + "'. Options look like --name value.");
                string name = arg.Substring(2).ToLowerInvariant();
                string value = "true";
                if (i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal))
                {
                    value = args[i + 1];
                    i++;
                }

                if (_Values.ContainsKey(name)) throw new UsageException("Option --" + name + " is given more than once.");
                _Values[name] = value;
                shown.Add("--" + name);
                if (value != "true") shown.Add(SecretOptions.Contains(name) ? "(set)" : Quote(value));
            }

            CommandLine = String.Join(" ", shown);
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Whether an option was given.
        /// </summary>
        /// <param name="name">Option name without dashes.</param>
        /// <returns>True when given.</returns>
        public bool Has(string name)
        {
            return _Values.ContainsKey(name);
        }

        /// <summary>
        /// A string option.
        /// </summary>
        /// <param name="name">Option name without dashes.</param>
        /// <param name="defaultValue">Value when the option is not given.</param>
        /// <returns>Value.</returns>
        public string GetString(string name, string defaultValue)
        {
            string? value;
            if (!_Values.TryGetValue(name, out value)) value = defaultValue;
            Record(name, value);
            return value;
        }

        /// <summary>
        /// An optional string option.
        /// </summary>
        /// <param name="name">Option name without dashes.</param>
        /// <returns>Value, or null when not given.</returns>
        public string? GetOptional(string name)
        {
            string? value;
            _Values.TryGetValue(name, out value);
            Record(name, value ?? "(none)");
            return value;
        }

        /// <summary>
        /// An integer option.
        /// </summary>
        /// <param name="name">Option name without dashes.</param>
        /// <param name="defaultValue">Value when the option is not given.</param>
        /// <param name="minimum">Smallest accepted value.</param>
        /// <param name="maximum">Largest accepted value.</param>
        /// <returns>Value.</returns>
        /// <exception cref="UsageException">Thrown when the value is not an integer in range.</exception>
        public int GetInt(string name, int defaultValue, int minimum, int maximum)
        {
            string? raw;
            int value = defaultValue;
            if (_Values.TryGetValue(name, out raw) && !Int32.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
                throw new UsageException("--" + name + " must be an integer.");
            if (value < minimum || value > maximum) throw new UsageException("--" + name + " must be from " + minimum + " to " + maximum + ".");
            Record(name, value.ToString(CultureInfo.InvariantCulture));
            return value;
        }

        /// <summary>
        /// A floating point option.
        /// </summary>
        /// <param name="name">Option name without dashes.</param>
        /// <param name="defaultValue">Value when the option is not given.</param>
        /// <param name="minimum">Smallest accepted value.</param>
        /// <param name="maximum">Largest accepted value.</param>
        /// <returns>Value.</returns>
        /// <exception cref="UsageException">Thrown when the value is not a number in range.</exception>
        public double GetDouble(string name, double defaultValue, double minimum, double maximum)
        {
            string? raw;
            double value = defaultValue;
            if (_Values.TryGetValue(name, out raw) && !Double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                throw new UsageException("--" + name + " must be a number.");
            if (Double.IsNaN(value) || value < minimum || value > maximum) throw new UsageException("--" + name + " must be from " + minimum.ToString(CultureInfo.InvariantCulture) + " to " + maximum.ToString(CultureInfo.InvariantCulture) + ".");
            Record(name, value.ToString("R", CultureInfo.InvariantCulture));
            return value;
        }

        /// <summary>
        /// A boolean flag. A bare --flag means true; "--flag false" turns it off.
        /// </summary>
        /// <param name="name">Option name without dashes.</param>
        /// <param name="defaultValue">Value when the flag is not given.</param>
        /// <returns>Value.</returns>
        /// <exception cref="UsageException">Thrown when the value is not true or false.</exception>
        public bool GetBool(string name, bool defaultValue)
        {
            string? raw;
            bool value = defaultValue;
            if (_Values.TryGetValue(name, out raw) && !Boolean.TryParse(raw, out value)) throw new UsageException("--" + name + " must be true or false.");
            Record(name, value ? "true" : "false");
            return value;
        }

        /// <summary>
        /// A comma separated list option.
        /// </summary>
        /// <param name="name">Option name without dashes.</param>
        /// <param name="defaultValue">Comma separated value when the option is not given.</param>
        /// <returns>Non-empty trimmed entries.</returns>
        public List<string> GetList(string name, string defaultValue)
        {
            string raw = GetString(name, defaultValue);
            return raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        }

        /// <summary>
        /// A comma separated list of integers.
        /// </summary>
        /// <param name="name">Option name without dashes.</param>
        /// <param name="defaultValue">Comma separated value when the option is not given.</param>
        /// <param name="minimum">Smallest accepted entry.</param>
        /// <param name="maximum">Largest accepted entry.</param>
        /// <returns>Entries.</returns>
        /// <exception cref="UsageException">Thrown when an entry is not an integer in range, or the list is empty.</exception>
        public List<int> GetIntList(string name, string defaultValue, int minimum, int maximum)
        {
            List<int> values = new List<int>();
            foreach (string entry in GetList(name, defaultValue))
            {
                int value;
                if (!Int32.TryParse(entry, NumberStyles.Integer, CultureInfo.InvariantCulture, out value) || value < minimum || value > maximum)
                    throw new UsageException("--" + name + " entries must be integers from " + minimum + " to " + maximum + ".");
                values.Add(value);
            }

            if (values.Count < 1) throw new UsageException("--" + name + " must name at least one value.");
            return values;
        }

        /// <summary>
        /// Fail when an option was given that the command did not read.
        /// </summary>
        /// <exception cref="UsageException">Thrown for the first unknown option.</exception>
        public void EnsureNoUnknown()
        {
            foreach (string name in _Values.Keys)
            {
                if (!_Read.Contains(name)) throw new UsageException("Unknown option --" + name + " for command '" + Command + "'.");
            }
        }

        #endregion

        #region Private-Methods

        private void Record(string name, string value)
        {
            _Read.Add(name);
            Used[name] = SecretOptions.Contains(name) ? "(set)" : value;
        }

        private static string Quote(string value)
        {
            return value.IndexOfAny(new char[] { ' ', '"', '\'' }) >= 0 ? "\"" + value.Replace("\"", "\\\"") + "\"" : value;
        }

        #endregion
    }
}

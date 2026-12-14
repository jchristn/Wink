namespace Test.Relay.Benchmark.Metrics
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// One scrape of the relay's Prometheus endpoint. The counters are server-wide, so any other traffic during a phase
    /// shows up in the difference.
    /// </summary>
    public class PrometheusSnapshot
    {
        #region Public-Members

        /// <summary>
        /// Samples.
        /// </summary>
        public List<PrometheusSample> Samples { get; } = new List<PrometheusSample>();

        #endregion

        #region Public-Methods

        /// <summary>
        /// Scrape the endpoint.
        /// </summary>
        /// <param name="http">Pooled client.</param>
        /// <param name="url">Scrape URL.</param>
        /// <param name="host">Host header the endpoint answers to.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Snapshot, or null when the endpoint cannot be read.</returns>
        public static async Task<PrometheusSnapshot?> ScrapeAsync(HttpClient http, string url, string host, CancellationToken token)
        {
            if (String.IsNullOrWhiteSpace(url)) return null;
            try
            {
                using (HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, url))
                {
                    if (!String.IsNullOrWhiteSpace(host)) request.Headers.Host = host;
                    using (HttpResponseMessage response = await http.SendAsync(request, token).ConfigureAwait(false))
                    {
                        if (!response.IsSuccessStatusCode) return null;
                        string text = await response.Content.ReadAsStringAsync(token).ConfigureAwait(false);
                        return Parse(text);
                    }
                }
            }
            catch (HttpRequestException)
            {
                return null;
            }
        }

        /// <summary>
        /// Parse the text format.
        /// </summary>
        /// <param name="text">Scrape body.</param>
        /// <returns>Snapshot.</returns>
        public static PrometheusSnapshot Parse(string text)
        {
            PrometheusSnapshot snapshot = new PrometheusSnapshot();
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length < 1 || line.StartsWith('#')) continue;
                PrometheusSample sample = new PrometheusSample();
                int brace = line.IndexOf('{');
                int valueStart;
                if (brace >= 0)
                {
                    int close = line.LastIndexOf('}');
                    if (close < brace) continue;
                    sample.Name = line.Substring(0, brace);
                    ParseLabels(line.Substring(brace + 1, close - brace - 1), sample.Labels);
                    valueStart = close + 1;
                }
                else
                {
                    int space = line.IndexOf(' ');
                    if (space < 0) continue;
                    sample.Name = line.Substring(0, space);
                    valueStart = space;
                }

                string[] rest = line.Substring(valueStart).Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
                double value;
                if (rest.Length < 1 || !Double.TryParse(rest[0], NumberStyles.Float, CultureInfo.InvariantCulture, out value)) continue;
                sample.Value = value;
                snapshot.Samples.Add(sample);
            }

            return snapshot;
        }

        /// <summary>
        /// Sum of every sample of a metric whose labels contain the given ones (a value that ends with '*' matches a prefix).
        /// </summary>
        /// <param name="name">Metric name.</param>
        /// <param name="labels">Required labels, or null.</param>
        /// <returns>Sum.</returns>
        public double Sum(string name, IReadOnlyDictionary<string, string>? labels)
        {
            return Samples.Where(s => s.Name == name && Matches(s, labels)).Sum(s => s.Value);
        }

        #endregion

        #region Private-Methods

        private static bool Matches(PrometheusSample sample, IReadOnlyDictionary<string, string>? labels)
        {
            if (labels == null) return true;
            foreach (KeyValuePair<string, string> wanted in labels)
            {
                string? value;
                if (!sample.Labels.TryGetValue(wanted.Key, out value)) return false;
                if (wanted.Value.EndsWith('*'))
                {
                    if (!value.StartsWith(wanted.Value.Substring(0, wanted.Value.Length - 1), StringComparison.Ordinal)) return false;
                }
                else if (value != wanted.Value) return false;
            }

            return true;
        }

        private static void ParseLabels(string text, Dictionary<string, string> labels)
        {
            int i = 0;
            while (i < text.Length)
            {
                int equals = text.IndexOf('=', i);
                if (equals < 0) return;
                string name = text.Substring(i, equals - i).Trim().TrimStart(',').Trim();
                int quote = text.IndexOf('"', equals);
                if (quote < 0) return;
                System.Text.StringBuilder value = new System.Text.StringBuilder();
                int j = quote + 1;
                while (j < text.Length && text[j] != '"')
                {
                    if (text[j] == '\\' && j + 1 < text.Length)
                    {
                        j++;
                        value.Append(text[j] == 'n' ? '\n' : text[j]);
                    }
                    else value.Append(text[j]);
                    j++;
                }

                labels[name] = value.ToString();
                i = j + 1;
            }
        }

        #endregion
    }
}

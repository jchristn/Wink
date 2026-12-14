namespace Test.Relay.Benchmark.Client
{
    using System;
    using System.Collections.Generic;
    using System.Net.Http;
    using System.Net.Http.Json;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Client for the Expo stub's control routes under /stub. Thread safety: safe for concurrent use.
    /// </summary>
    public class StubClient
    {
        #region Private-Members

        private readonly HttpClient _Http;
        private readonly string _BaseUrl;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="http">Pooled client.</param>
        /// <param name="baseUrl">Stub base URL.</param>
        /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
        public StubClient(HttpClient http, string baseUrl)
        {
            _Http = http ?? throw new ArgumentNullException(nameof(http));
            _BaseUrl = (baseUrl ?? throw new ArgumentNullException(nameof(baseUrl))).TrimEnd('/');
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Whether the stub answers its health route.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>True when healthy.</returns>
        public async Task<bool> IsHealthyAsync(CancellationToken token)
        {
            try
            {
                using (HttpResponseMessage response = await _Http.GetAsync(_BaseUrl + "/stub/health", token).ConfigureAwait(false))
                {
                    return response.IsSuccessStatusCode;
                }
            }
            catch (HttpRequestException)
            {
                return false;
            }
        }

        /// <summary>
        /// Set the mode.
        /// </summary>
        /// <param name="mode">Mode.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="HttpRequestException">Thrown when the stub refuses.</exception>
        public async Task SetModeAsync(StubModeBody mode, CancellationToken token)
        {
            using (HttpResponseMessage response = await _Http.PostAsJsonAsync(_BaseUrl + "/stub/mode", mode, BenchmarkJson.Compact, token).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
            }
        }

        /// <summary>
        /// Read the counters.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Counters.</returns>
        /// <exception cref="HttpRequestException">Thrown when the stub cannot be reached.</exception>
        public async Task<StubStats> GetStatsAsync(CancellationToken token)
        {
            StubStats? stats = await _Http.GetFromJsonAsync<StubStats>(_BaseUrl + "/stub/stats", BenchmarkJson.Compact, token).ConfigureAwait(false);
            return stats ?? new StubStats();
        }

        /// <summary>
        /// Messages received that carry an event ID.
        /// </summary>
        /// <param name="eventId">Event ID.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Messages in order of arrival.</returns>
        /// <exception cref="HttpRequestException">Thrown when the stub cannot be reached.</exception>
        public async Task<List<StubMessage>> GetMessagesAsync(string eventId, CancellationToken token)
        {
            List<StubMessage>? messages = await _Http.GetFromJsonAsync<List<StubMessage>>(_BaseUrl + "/stub/messages?eventId=" + Uri.EscapeDataString(eventId), BenchmarkJson.Compact, token).ConfigureAwait(false);
            return messages ?? new List<StubMessage>();
        }

        /// <summary>
        /// Forget every record and counter, and go back to Ok mode.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="HttpRequestException">Thrown when the stub refuses.</exception>
        public async Task ResetAsync(CancellationToken token)
        {
            using (HttpResponseMessage response = await _Http.PostAsync(_BaseUrl + "/stub/reset", null, token).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
            }
        }

        #endregion
    }
}

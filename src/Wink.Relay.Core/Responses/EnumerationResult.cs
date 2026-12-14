namespace Wink.Relay.Core.Responses
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json.Serialization;
    using Wink.Relay.Core.Requests;

    /// <summary>
    /// One page of records from an enumeration.
    /// </summary>
    /// <typeparam name="T">Record type.</typeparam>
    public class EnumerationResult<T>
    {
        #region Public-Members

        /// <summary>
        /// Whether the enumeration succeeded.
        /// </summary>
        [JsonPropertyOrder(0)]
        public bool Success { get; set; } = true;

        /// <summary>
        /// Effective page size after server clamping.
        /// </summary>
        [JsonPropertyOrder(1)]
        public int MaxResults { get; set; } = 100;

        /// <summary>
        /// Records skipped before this page.
        /// </summary>
        [JsonPropertyOrder(2)]
        public int Skip { get; set; } = 0;

        /// <summary>
        /// Token to pass in the next query to continue after this page. Null when EndOfResults is true.
        /// </summary>
        [JsonPropertyOrder(3)]
        public string? ContinuationToken { get; set; } = null;

        /// <summary>
        /// Whether this is the last page.
        /// </summary>
        [JsonPropertyOrder(4)]
        public bool EndOfResults { get; set; } = true;

        /// <summary>
        /// Total records matching the query's filters.
        /// </summary>
        [JsonPropertyOrder(5)]
        public long TotalRecords { get; set; } = 0;

        /// <summary>
        /// Matching records remaining after this page.
        /// </summary>
        [JsonPropertyOrder(6)]
        public long RecordsRemaining { get; set; } = 0;

        /// <summary>
        /// Server time spent producing this page, in milliseconds.
        /// </summary>
        [JsonPropertyOrder(7)]
        public double TotalMs { get; set; } = 0;

        /// <summary>
        /// Records in this page. Never more than MaxResults.
        /// </summary>
        [JsonPropertyOrder(999)]
        public List<T> Objects
        {
            get
            {
                return _Objects;
            }
            set
            {
                _Objects = value ?? new List<T>();
            }
        }

        #endregion

        #region Private-Members

        private List<T> _Objects = new List<T>();

        #endregion

        #region Public-Methods

        /// <summary>
        /// Build a page.
        /// </summary>
        /// <param name="query">Query that produced the page.</param>
        /// <param name="totalRecords">Total records matching the query's filters.</param>
        /// <param name="recordsRemaining">Matching records after this page.</param>
        /// <param name="objects">Page contents.</param>
        /// <param name="continuationToken">Token for the next page.</param>
        /// <returns>Result.</returns>
        /// <exception cref="ArgumentNullException">Thrown when query is null.</exception>
        public static EnumerationResult<T> Build(EnumerationQuery query, long totalRecords, long recordsRemaining, List<T> objects, string? continuationToken)
        {
            if (query == null) throw new ArgumentNullException(nameof(query));

            long remaining = Math.Max(0, recordsRemaining);
            return new EnumerationResult<T>
            {
                MaxResults = query.MaxResults,
                Skip = String.IsNullOrWhiteSpace(query.ContinuationToken) ? query.Skip : 0,
                TotalRecords = totalRecords,
                RecordsRemaining = remaining,
                EndOfResults = remaining < 1,
                ContinuationToken = remaining < 1 ? null : continuationToken,
                Objects = objects
            };
        }

        #endregion
    }
}

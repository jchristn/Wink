namespace Wink.Relay.Sdk
{
    using System.Collections.Generic;

    /// <summary>
    /// One page of records.
    /// </summary>
    /// <typeparam name="T">Record type.</typeparam>
    public class EnumerationResult<T>
    {
        #region Public-Members

        /// <summary>
        /// True on success.
        /// </summary>
        public bool Success { get; set; } = true;

        /// <summary>
        /// Records per page.
        /// </summary>
        public int MaxResults { get; set; } = 100;

        /// <summary>
        /// Records skipped.
        /// </summary>
        public int Skip { get; set; } = 0;

        /// <summary>
        /// Token for the next page, or null at the end.
        /// </summary>
        public string? ContinuationToken { get; set; } = null;

        /// <summary>
        /// True when there are no more pages.
        /// </summary>
        public bool EndOfResults { get; set; } = true;

        /// <summary>
        /// Records that match.
        /// </summary>
        public long TotalRecords { get; set; } = 0;

        /// <summary>
        /// Records after this page.
        /// </summary>
        public long RecordsRemaining { get; set; } = 0;

        /// <summary>
        /// Time the relay spent, in milliseconds.
        /// </summary>
        public double TotalMs { get; set; } = 0;

        /// <summary>
        /// Records. Never null.
        /// </summary>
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
    }
}

namespace Wink.Relay.Core.Requests
{
    using System;
    using Wink.Relay.Core.Enums;

    /// <summary>
    /// Paging, ordering, and filtering for any operation that returns more than one record.
    /// </summary>
    public class EnumerationQuery
    {
        #region Public-Members

        /// <summary>
        /// Maximum records to return in this page. Minimum 1, maximum 1000, default 100.
        /// </summary>
        public int MaxResults
        {
            get
            {
                return _MaxResults;
            }
            set
            {
                _MaxResults = Math.Clamp(value, 1, 1000);
            }
        }

        /// <summary>
        /// Records to skip before the page starts. Minimum 0, default 0. Ignored when a continuation token is supplied.
        /// </summary>
        public int Skip
        {
            get
            {
                return _Skip;
            }
            set
            {
                _Skip = Math.Max(0, value);
            }
        }

        /// <summary>
        /// Continuation token from the previous page. Null for the first page.
        /// </summary>
        public string? ContinuationToken { get; set; } = null;

        /// <summary>
        /// Result ordering. Default CreatedDescending.
        /// </summary>
        public EnumerationOrderEnum Ordering { get; set; } = EnumerationOrderEnum.CreatedDescending;

        /// <summary>
        /// Only records created at or after this UTC time.
        /// </summary>
        public DateTime? CreatedAfterUtc { get; set; } = null;

        /// <summary>
        /// Only records created before this UTC time.
        /// </summary>
        public DateTime? CreatedBeforeUtc { get; set; } = null;

        /// <summary>
        /// Case-insensitive substring filter on the entity's primary text fields.
        /// </summary>
        public string? Search { get; set; } = null;

        #endregion

        #region Private-Members

        private int _MaxResults = 100;
        private int _Skip = 0;

        #endregion
    }
}

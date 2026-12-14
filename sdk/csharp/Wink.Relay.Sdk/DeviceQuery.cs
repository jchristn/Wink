namespace Wink.Relay.Sdk
{
    using System;

    /// <summary>
    /// Paging and filters for the device list.
    /// </summary>
    public class DeviceQuery
    {
        /// <summary>
        /// Records per page, 1 to 1000.
        /// </summary>
        public int MaxResults { get; set; } = 100;

        /// <summary>
        /// Records to skip. Ignored with a continuation token.
        /// </summary>
        public int Skip { get; set; } = 0;

        /// <summary>
        /// ContinuationToken from the previous page, or null for the first page.
        /// </summary>
        public string? ContinuationToken { get; set; } = null;

        /// <summary>
        /// Order.
        /// </summary>
        public EnumerationOrderEnum Ordering { get; set; } = EnumerationOrderEnum.CreatedDescending;

        /// <summary>
        /// Created at or after this time.
        /// </summary>
        public DateTime? CreatedAfterUtc { get; set; } = null;

        /// <summary>
        /// Created before this time.
        /// </summary>
        public DateTime? CreatedBeforeUtc { get; set; } = null;

        /// <summary>
        /// Text to find in the device identifier.
        /// </summary>
        public string? Search { get; set; } = null;

        /// <summary>
        /// Only this platform.
        /// </summary>
        public PlatformEnum? Platform { get; set; } = null;

        /// <summary>
        /// Only active (true) or inactive (false) devices.
        /// </summary>
        public bool? Active { get; set; } = null;
    }
}

namespace Wink.Core.Requests
{
    using System;
    using Wink.Core.Enums;

    /// <summary>
    /// Paging and filters for events.
    /// </summary>
    public class CameraEventQuery : EnumerationQuery
    {
        /// <summary>
        /// Match the camera.
        /// </summary>
        public string? CameraId { get; set; } = null;

        /// <summary>
        /// Match the kind of event.
        /// </summary>
        public CameraEventTypeEnum? EventType { get; set; } = null;

        /// <summary>
        /// Match reviewed or unreviewed events.
        /// </summary>
        public bool? Acknowledged { get; set; } = null;

        /// <summary>
        /// Events that start at or after this time.
        /// </summary>
        public DateTime? FromUtc { get; set; } = null;

        /// <summary>
        /// Events that start before this time.
        /// </summary>
        public DateTime? ToUtc { get; set; } = null;
    }
}

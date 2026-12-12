namespace Wink.Core.Requests
{
    using Wink.Core.Enums;

    /// <summary>
    /// Paging and filters for cameras.
    /// </summary>
    public class CameraQuery : EnumerationQuery
    {
        /// <summary>
        /// Match the status.
        /// </summary>
        public CameraStatusEnum? Status { get; set; } = null;

        /// <summary>
        /// Match the active flag.
        /// </summary>
        public bool? Active { get; set; } = null;

        /// <summary>
        /// Only cameras that were found and not yet confirmed by a person, or only the others.
        /// </summary>
        public bool? IsNew { get; set; } = null;
    }
}

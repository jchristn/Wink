namespace Wink.Server.Classes
{
    using System;
    using Wink.Core.Enums;

    /// <summary>
    /// Contents of a media link. Clients see only its encrypted form.
    /// </summary>
    public class MediaTicket
    {
        /// <summary>
        /// What the link opens.
        /// </summary>
        public MediaTicketKindEnum Kind { get; set; } = MediaTicketKindEnum.Snapshot;

        /// <summary>
        /// Camera identifier.
        /// </summary>
        public string CameraId { get; set; } = String.Empty;

        /// <summary>
        /// Event identifier, recording identifier, or live stream key.
        /// </summary>
        public string ResourceId { get; set; } = String.Empty;

        /// <summary>
        /// Kind of caller that the link was made for.
        /// </summary>
        public PrincipalTypeEnum PrincipalType { get; set; } = PrincipalTypeEnum.User;

        /// <summary>
        /// Identifier of the caller that the link was made for.
        /// </summary>
        public string? PrincipalId { get; set; } = null;

        /// <summary>
        /// Session that the link was made in. The link stops working when the session ends.
        /// </summary>
        public string? SessionId { get; set; } = null;

        /// <summary>
        /// True for a picture link in a webhook alert. It works without a session until it expires.
        /// </summary>
        public bool Alert { get; set; } = false;

        /// <summary>
        /// Expiry.
        /// </summary>
        public DateTime ExpiresUtc { get; set; } = DateTime.UtcNow;
    }
}

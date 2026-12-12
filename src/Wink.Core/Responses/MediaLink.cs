namespace Wink.Core.Responses
{
    using System;

    /// <summary>
    /// A temporary link to media. It carries its own authorization, so a video player can open it without headers.
    /// </summary>
    public class MediaLink
    {
        /// <summary>
        /// URL relative to the server.
        /// </summary>
        public string Url { get; set; } = String.Empty;

        /// <summary>
        /// When the link stops working.
        /// </summary>
        public DateTime ExpiresUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Content type.
        /// </summary>
        public string? ContentType { get; set; } = null;
    }
}

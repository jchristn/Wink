namespace Wink.Server.Classes
{
    /// <summary>
    /// What a media ticket opens.
    /// </summary>
    public enum MediaTicketKindEnum
    {
        /// <summary>
        /// Event snapshot.
        /// </summary>
        Snapshot,

        /// <summary>
        /// Recording.
        /// </summary>
        Recording,

        /// <summary>
        /// Live stream.
        /// </summary>
        Live,

        /// <summary>
        /// Playlist over the recordings of a camera.
        /// </summary>
        Playback,

        /// <summary>
        /// Saved clip.
        /// </summary>
        Clip
    }
}

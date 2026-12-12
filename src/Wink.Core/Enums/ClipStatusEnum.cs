namespace Wink.Core.Enums
{
    /// <summary>
    /// State of a saved clip.
    /// </summary>
    public enum ClipStatusEnum
    {
        /// <summary>
        /// Being cut from the recordings.
        /// </summary>
        Processing,

        /// <summary>
        /// Ready to watch and download.
        /// </summary>
        Ready,

        /// <summary>
        /// Could not be made. StatusMessage says why.
        /// </summary>
        Failed
    }
}

namespace Wink.Core.Enums
{
    /// <summary>
    /// When a camera records.
    /// </summary>
    public enum RecordingModeEnum
    {
        /// <summary>
        /// Never.
        /// </summary>
        Off,

        /// <summary>
        /// Always.
        /// </summary>
        Continuous,

        /// <summary>
        /// Keep only segments around motion.
        /// </summary>
        Motion
    }
}

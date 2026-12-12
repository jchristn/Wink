namespace Wink.Core.Requests
{
    /// <summary>
    /// Request to rename a clip.
    /// </summary>
    public class ClipUpdateRequest
    {
        #region Public-Members

        /// <summary>
        /// New name, 1 to 128 characters.
        /// </summary>
        public string? Name { get; set; } = null;

        #endregion
    }
}

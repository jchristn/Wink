namespace Wink.Core.Requests
{
    using System;

    /// <summary>
    /// New name for a clip.
    /// </summary>
    public class ClipUpdateRequest
    {
        #region Public-Members

        /// <summary>
        /// Name.
        /// </summary>
        public string Name { get; set; } = String.Empty;

        #endregion
    }
}

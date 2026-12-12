namespace Wink.Core.Requests
{
    using Wink.Core.Enums;

    /// <summary>
    /// Paging and filters for AI connections.
    /// </summary>
    public class AiConnectionQuery : EnumerationQuery
    {
        #region Public-Members

        /// <summary>
        /// Match endpoints or harnesses.
        /// </summary>
        public AiConnectionKindEnum? Kind { get; set; } = null;

        /// <summary>
        /// Match the active flag.
        /// </summary>
        public bool? Active { get; set; } = null;

        #endregion
    }
}

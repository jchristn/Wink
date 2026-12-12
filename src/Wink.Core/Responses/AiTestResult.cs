namespace Wink.Core.Responses
{
    /// <summary>
    /// Result of testing an AI connection.
    /// </summary>
    public class AiTestResult
    {
        #region Public-Members

        /// <summary>
        /// Whether it answered.
        /// </summary>
        public bool Success { get; set; } = false;

        /// <summary>
        /// What went wrong, or what answered.
        /// </summary>
        public string? Message { get; set; } = null;

        /// <summary>
        /// Time taken.
        /// </summary>
        public double DurationMs { get; set; } = 0;

        #endregion
    }
}

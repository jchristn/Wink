namespace Wink.Core.Requests
{
    /// <summary>
    /// Marks an event as reviewed, or not.
    /// </summary>
    public class AcknowledgeRequest
    {
        /// <summary>
        /// New value.
        /// </summary>
        public bool Acknowledged { get; set; } = true;
    }
}

namespace Wink.Core.Enums
{
    /// <summary>
    /// How a field of an AI connection is entered.
    /// </summary>
    public enum AiFieldTypeEnum
    {
        /// <summary>
        /// Plain text.
        /// </summary>
        Text,

        /// <summary>
        /// An http or https URL.
        /// </summary>
        Url,

        /// <summary>
        /// One of Options.
        /// </summary>
        Choice,

        /// <summary>
        /// A secret on one line. Stored encrypted and never returned.
        /// </summary>
        Secret,

        /// <summary>
        /// A secret with several lines, such as a JSON key file. Stored encrypted and never returned.
        /// </summary>
        SecretText
    }
}

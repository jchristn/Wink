namespace Wink.Core.Responses
{
    using System;
    using System.Collections.Generic;
    using Wink.Core.Enums;

    /// <summary>
    /// A field of an AI connection.
    /// </summary>
    public class AiFieldDefinition
    {
        #region Public-Members

        /// <summary>
        /// Name, as used in Fields or Secrets.
        /// </summary>
        public string Name { get; set; } = String.Empty;

        /// <summary>
        /// English label.
        /// </summary>
        public string Label { get; set; } = String.Empty;

        /// <summary>
        /// How it is entered.
        /// </summary>
        public AiFieldTypeEnum Type { get; set; } = AiFieldTypeEnum.Text;

        /// <summary>
        /// Whether it must have a value.
        /// </summary>
        public bool Required { get; set; } = false;

        /// <summary>
        /// Value used when empty.
        /// </summary>
        public string? Default { get; set; } = null;

        /// <summary>
        /// Allowed values of a choice.
        /// </summary>
        public List<string> Options { get; set; } = new List<string>();

        /// <summary>
        /// Show this field only when this other field has the value in ShowWhenValue.
        /// </summary>
        public string? ShowWhenField { get; set; } = null;

        /// <summary>
        /// Value of ShowWhenField that shows this field. Several values are separated with |.
        /// </summary>
        public string? ShowWhenValue { get; set; } = null;

        #endregion
    }
}

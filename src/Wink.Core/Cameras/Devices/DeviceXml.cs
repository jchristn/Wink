namespace Wink.Core.Cameras.Devices
{
    using System;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Xml;
    using System.Xml.Linq;

    /// <summary>
    /// Reads the XML that camera web interfaces send, safely and without regard to namespaces.
    /// </summary>
    public static class DeviceXml
    {
        /// <summary>
        /// Parse XML.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <returns>Root, or null when the text is not XML.</returns>
        public static XElement? Parse(string? text)
        {
            if (String.IsNullOrWhiteSpace(text)) return null;
            try
            {
                using (StringReader reader = new StringReader(text))
                using (XmlReader xml = XmlReader.Create(reader, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
                {
                    return XElement.Load(xml);
                }
            }
            catch (XmlException)
            {
                return null;
            }
        }

        /// <summary>
        /// Text of the first element with a name.
        /// </summary>
        /// <param name="parent">Parent.</param>
        /// <param name="name">Local name.</param>
        /// <returns>Text, or null when empty or missing.</returns>
        public static string? Text(XElement? parent, string name)
        {
            string? value = parent?.Descendants().FirstOrDefault(e => e.Name.LocalName == name)?.Value.Trim();
            return String.IsNullOrEmpty(value) ? null : value;
        }

        /// <summary>
        /// Set the text of the first element with a name.
        /// </summary>
        /// <param name="parent">Parent.</param>
        /// <param name="name">Local name.</param>
        /// <param name="value">Text.</param>
        /// <returns>True when the element was there.</returns>
        public static bool Set(XElement parent, string name, string value)
        {
            XElement? element = parent.Descendants().FirstOrDefault(e => e.Name.LocalName == name);
            if (element == null) return false;
            element.Value = value;
            return true;
        }

        /// <summary>
        /// Read a local time such as 2026-12-14T09:26:29-08:00 or 2026-12-14 09:26:29, keeping the time as written.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <returns>Time, or null.</returns>
        public static DateTime? LocalTime(string? text)
        {
            if (text == null || text.Length < 19) return null;
            DateTime value;
            string head = text.Substring(0, 19).Replace(' ', 'T');
            return DateTime.TryParseExact(head, "yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out value) ? DateTime.SpecifyKind(value, DateTimeKind.Unspecified) : null;
        }
    }
}

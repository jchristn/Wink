namespace Test.Shared
{
    using System;
    using System.Collections.Generic;
    using System.Text;

    /// <summary>
    /// A request that a fake alert receiver got.
    /// </summary>
    public sealed class FakeRequest
    {
        /// <summary>
        /// Method.
        /// </summary>
        public string Method { get; set; } = String.Empty;

        /// <summary>
        /// Path, without the query.
        /// </summary>
        public string Path { get; set; } = String.Empty;

        /// <summary>
        /// Query parameters, decoded.
        /// </summary>
        public Dictionary<string, string> Query { get; set; } = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>
        /// Headers.
        /// </summary>
        public Dictionary<string, string> Headers { get; set; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Content type.
        /// </summary>
        public string? ContentType { get; set; } = null;

        /// <summary>
        /// Body.
        /// </summary>
        public byte[] Body { get; set; } = Array.Empty<byte>();

        /// <summary>
        /// Body as UTF-8 text.
        /// </summary>
        public string Text
        {
            get
            {
                return Encoding.UTF8.GetString(Body);
            }
        }

        /// <summary>
        /// A header, or null.
        /// </summary>
        /// <param name="name">Name.</param>
        /// <returns>Value.</returns>
        public string? Header(string name)
        {
            string? value;
            return Headers.TryGetValue(name, out value) ? value : null;
        }
    }
}

namespace Test.Relay.Benchmark
{
    using System.Text.Encodings.Web;
    using System.Text.Json;
    using System.Text.Json.Serialization;

    /// <summary>
    /// JSON settings. Property names stay PascalCase (the relay's convention), reading is case-insensitive, and enums are
    /// strings.
    /// </summary>
    public static class BenchmarkJson
    {
        /// <summary>
        /// Indented output, for reports and datasets.
        /// </summary>
        public static readonly JsonSerializerOptions Indented = Create(true);

        /// <summary>
        /// Compact output, for request bodies.
        /// </summary>
        public static readonly JsonSerializerOptions Compact = Create(false);

        private static JsonSerializerOptions Create(bool indented)
        {
            JsonSerializerOptions options = new JsonSerializerOptions
            {
                WriteIndented = indented,
                PropertyNameCaseInsensitive = true,
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
                Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                ReadCommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true
            };

            options.Converters.Add(new JsonStringEnumConverter());
            return options;
        }
    }
}

namespace Test.Relay.Benchmark.Reporting
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Text;
    using System.Text.Json;

    /// <summary>
    /// benchmarks/baselines.json: published results per dataset, shown next to the product's numbers.
    /// </summary>
    public class BaselinesFile
    {
        #region Public-Members

        /// <summary>
        /// Baselines per dataset or workload name.
        /// </summary>
        public Dictionary<string, DatasetBaselines> Datasets { get; set; } = new Dictionary<string, DatasetBaselines>(StringComparer.Ordinal);

        #endregion

        #region Public-Methods

        /// <summary>
        /// Read benchmarks/baselines.json from the repository, if present.
        /// </summary>
        /// <param name="repositoryRoot">Repository root, or null.</param>
        /// <returns>Baselines; empty when the file is missing or unreadable.</returns>
        public static BaselinesFile Load(string? repositoryRoot)
        {
            if (repositoryRoot == null) return new BaselinesFile();
            string path = Path.Combine(repositoryRoot, "benchmarks", "baselines.json");
            if (!File.Exists(path)) return new BaselinesFile();
            try
            {
                return JsonSerializer.Deserialize<BaselinesFile>(File.ReadAllText(path, Encoding.UTF8), BenchmarkJson.Indented) ?? new BaselinesFile();
            }
            catch (JsonException)
            {
                return new BaselinesFile();
            }
        }

        /// <summary>
        /// A one-line description of the published baselines for a dataset.
        /// </summary>
        /// <param name="dataset">Dataset or workload name.</param>
        /// <returns>Text.</returns>
        public string Describe(string dataset)
        {
            DatasetBaselines? baselines;
            if (!Datasets.TryGetValue(dataset, out baselines))
            {
                if (!Datasets.TryGetValue("*", out baselines)) return "Published baselines: none listed in benchmarks/baselines.json.";
            }

            if (baselines.Published.Count < 1) return "Published baselines: none. " + baselines.Note;
            List<string> parts = new List<string>();
            foreach (PublishedResult result in baselines.Published) parts.Add(result.Name + " " + result.Metric + " " + Markdown.Number(result.Value) + " (" + result.Source + ")");
            return "Published baselines: " + String.Join("; ", parts) + ". " + baselines.Note;
        }

        #endregion
    }
}

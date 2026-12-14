namespace Test.Relay.Benchmark.Datasets
{
    using System;
    using System.IO;
    using System.Security.Cryptography;
    using System.Text.Json;

    /// <summary>
    /// Reads a dataset file and its SHA-256.
    /// </summary>
    public static class DatasetLoader
    {
        /// <summary>
        /// Default dataset, relative to the repository root.
        /// </summary>
        public const string DefaultRelativePath = "benchmarks/datasets/relay-synthetic.json";

        /// <summary>
        /// Read a dataset.
        /// </summary>
        /// <param name="path">File path.</param>
        /// <param name="sha256">Lowercase hexadecimal SHA-256 of the file.</param>
        /// <returns>Dataset.</returns>
        /// <exception cref="FileNotFoundException">Thrown when the file does not exist.</exception>
        /// <exception cref="InvalidDataException">Thrown when the file is not a dataset.</exception>
        public static RelayDataset Load(string path, out string sha256)
        {
            if (!File.Exists(path)) throw new FileNotFoundException("Dataset not found: " + path, path);
            byte[] bytes = File.ReadAllBytes(path);
            sha256 = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            try
            {
                RelayDataset? dataset = JsonSerializer.Deserialize<RelayDataset>(bytes, BenchmarkJson.Indented);
                if (dataset == null) throw new InvalidDataException("Dataset " + path + " is empty.");
                return dataset;
            }
            catch (JsonException ex)
            {
                throw new InvalidDataException("Dataset " + path + " is not valid JSON: " + ex.Message, ex);
            }
        }

        /// <summary>
        /// Resolve the --dataset option against the repository root.
        /// </summary>
        /// <param name="arguments">Command line.</param>
        /// <returns>Absolute path.</returns>
        /// <exception cref="UsageException">Thrown when no path is given and the repository root is not found.</exception>
        public static string ResolvePath(BenchmarkArguments arguments)
        {
            string? given = arguments.GetOptional("dataset");
            if (given != null) return Path.GetFullPath(given);
            arguments.Used["dataset"] = DefaultRelativePath;
            return Path.Combine(RepositoryPaths.RequireRoot(), DefaultRelativePath.Replace('/', Path.DirectorySeparatorChar));
        }
    }
}

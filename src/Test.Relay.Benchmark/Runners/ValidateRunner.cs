namespace Test.Relay.Benchmark.Runners
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Relay.Benchmark.Datasets;

    /// <summary>
    /// The validate command: checks a dataset file against the schema and its own rules.
    /// </summary>
    public static class ValidateRunner
    {
        /// <summary>
        /// Run the command.
        /// </summary>
        /// <param name="arguments">Command line.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Exit code.</returns>
        public static Task<int> RunAsync(BenchmarkArguments arguments, CancellationToken token)
        {
            string path = DatasetLoader.ResolvePath(arguments);
            arguments.EnsureNoUnknown();
            token.ThrowIfCancellationRequested();
            string sha;
            RelayDataset dataset = DatasetLoader.Load(path, out sha);
            List<string> errors = DatasetValidator.Validate(dataset);
            List<DatasetProbe> probes = dataset.Corpora.SelectMany(c => c.Probes).ToList();
            Console.WriteLine("dataset: " + dataset.Name + " (" + path + ")");
            Console.WriteLine("sha256:  " + sha);
            Console.WriteLine("corpora: " + dataset.Corpora.Count + ", devices: " + dataset.Corpora.Sum(c => c.Devices.Count) + ", probes: " + probes.Count + " (" + probes.Count(p => p.Negative) + " negative)");
            Console.WriteLine("types:   " + String.Join(", ", probes.GroupBy(p => p.Type).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key + " " + g.Count())));
            foreach (string error in errors) Console.Error.WriteLine("error: " + error);
            Console.WriteLine(errors.Count == 0 ? "valid" : errors.Count + " errors");
            return Task.FromResult(errors.Count == 0 ? ExitCodes.Success : ExitCodes.Failure);
        }
    }
}

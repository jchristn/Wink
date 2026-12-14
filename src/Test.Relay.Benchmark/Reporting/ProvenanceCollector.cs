namespace Test.Relay.Benchmark.Reporting
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Reflection;
    using System.Runtime.InteropServices;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Relay.Benchmark.Client;

    /// <summary>
    /// Fills in a report's provenance: commits (dirty when anything changed, untracked files included), machine, runtime,
    /// and the image of every container in the bench compose project.
    /// </summary>
    public static class ProvenanceCollector
    {
        #region Private-Members

        // What the harness is made of: the harness code, its datasets and baselines, and the bench stack definition.
        private static readonly string[] _HarnessPaths = new string[] { "src/Test.Relay.Benchmark", "benchmarks" };

        #endregion

        #region Public-Methods

        /// <summary>
        /// Collect provenance.
        /// </summary>
        /// <param name="context">Benchmark context.</param>
        /// <param name="dataset">Dataset name, or null.</param>
        /// <param name="datasetSha256">Dataset hash, or null.</param>
        /// <returns>Provenance.</returns>
        public static async Task<Provenance> CollectAsync(BenchmarkContext context, string? dataset, string? datasetSha256)
        {
            CancellationToken token = context.Token;
            Provenance provenance = new Provenance
            {
                SutUrl = context.RelayUrl,
                StubUrl = context.StubUrl,
                Machine = context.RedactMachine ? "(redacted)" : Environment.MachineName,
                Os = RuntimeInformation.OSDescription + " " + RuntimeInformation.OSArchitecture,
                Cores = Environment.ProcessorCount,
                Runtime = RuntimeInformation.FrameworkDescription,
                Dataset = dataset,
                DatasetSha256 = datasetSha256,
                CommandLine = context.Arguments.CommandLine
            };

            provenance.HarnessVersion = typeof(ProvenanceCollector).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            provenance.Cpu = await CpuAsync(token).ConfigureAwait(false);

            RelayCall<HealthBody> health = await context.Relay.HealthAsync(token).ConfigureAwait(false);
            provenance.RelayVersion = health.Value?.Version;

            if (context.RepositoryRoot != null)
            {
                string root = context.RepositoryRoot;
                string? head = await ProcessRunner.RunAsync("git", new string[] { "rev-parse", "HEAD" }, root, token).ConfigureAwait(false);
                string? status = await ProcessRunner.RunAsync("git", new string[] { "status", "--porcelain", "--untracked-files=all" }, root, token).ConfigureAwait(false);
                if (head != null) provenance.ProductCommit = head + (String.IsNullOrEmpty(status) ? String.Empty : "-dirty");

                List<string> logArgs = new List<string> { "log", "-1", "--format=%H", "--" };
                logArgs.AddRange(_HarnessPaths);
                string? harness = await ProcessRunner.RunAsync("git", logArgs, root, token).ConfigureAwait(false);
                List<string> statusArgs = new List<string> { "status", "--porcelain", "--untracked-files=all", "--" };
                statusArgs.AddRange(_HarnessPaths);
                string? harnessStatus = await ProcessRunner.RunAsync("git", statusArgs, root, token).ConfigureAwait(false);
                if (harness != null) provenance.HarnessCommit = (harness.Length > 0 ? harness : "uncommitted") + (String.IsNullOrEmpty(harnessStatus) ? String.Empty : "-dirty");
            }

            provenance.Images = await ImagesAsync(context.ComposeProject, token).ConfigureAwait(false);
            provenance.ExternalServices.Add("Expo push service: replaced by the deterministic stub in this stack (" + context.StubUrl + "); no real push is sent.");
            return provenance;
        }

        #endregion

        #region Private-Methods

        private static async Task<string> CpuAsync(CancellationToken token)
        {
            if (OperatingSystem.IsMacOS())
            {
                string? brand = await ProcessRunner.RunAsync("sysctl", new string[] { "-n", "machdep.cpu.brand_string" }, null, token).ConfigureAwait(false);
                if (!String.IsNullOrEmpty(brand)) return brand;
            }

            if (OperatingSystem.IsLinux() && File.Exists("/proc/cpuinfo"))
            {
                string? line = File.ReadLines("/proc/cpuinfo").FirstOrDefault(l => l.StartsWith("model name", StringComparison.Ordinal));
                if (line != null && line.Contains(':')) return line.Substring(line.IndexOf(':') + 1).Trim();
            }

            string? identifier = Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER");
            return String.IsNullOrEmpty(identifier) ? RuntimeInformation.ProcessArchitecture.ToString() : identifier;
        }

        private static async Task<List<ImageDigest>> ImagesAsync(string project, CancellationToken token)
        {
            List<ImageDigest> images = new List<ImageDigest>();
            string? ids = await ProcessRunner.RunAsync("docker", new string[] { "ps", "--filter", "label=com.docker.compose.project=" + project, "--format", "{{.ID}}" }, null, token).ConfigureAwait(false);
            if (String.IsNullOrWhiteSpace(ids)) return images;

            foreach (string id in ids.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                string? container = await ProcessRunner.RunAsync("docker", new string[] { "inspect", "--format", "{{.Name}}|{{.Config.Image}}|{{.Image}}", id }, null, token).ConfigureAwait(false);
                if (container == null) continue;
                string[] parts = container.Split('|');
                if (parts.Length < 3) continue;
                ImageDigest image = new ImageDigest { Container = parts[0].TrimStart('/'), Image = parts[1], ImageId = parts[2] };
                string? details = await ProcessRunner.RunAsync("docker", new string[] { "image", "inspect", "--format", "{{json .RepoDigests}}|{{.Created}}", parts[2] }, null, token).ConfigureAwait(false);
                if (details != null)
                {
                    int bar = details.IndexOf('|');
                    if (bar > 0)
                    {
                        try
                        {
                            image.RepoDigests = JsonSerializer.Deserialize<List<string>>(details.Substring(0, bar)) ?? new List<string>();
                        }
                        catch (JsonException)
                        {
                        }

                        image.Created = details.Substring(bar + 1);
                    }
                }

                images.Add(image);
            }

            return images.OrderBy(i => i.Container, StringComparer.Ordinal).ToList();
        }

        #endregion
    }
}

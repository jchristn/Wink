namespace Test.Relay.Benchmark.Reporting
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Everything needed to tell what produced a report.
    /// </summary>
    public class Provenance
    {
        /// <summary>
        /// Relay URL.
        /// </summary>
        public string SutUrl { get; set; } = String.Empty;

        /// <summary>
        /// Expo stub URL.
        /// </summary>
        public string StubUrl { get; set; } = String.Empty;

        /// <summary>
        /// Version the relay reports on its health route.
        /// </summary>
        public string? RelayVersion { get; set; } = null;

        /// <summary>
        /// Commit of the working tree, with -dirty when anything (tracked or untracked) changed. The relay image is built from this tree by the bench scripts.
        /// </summary>
        public string? ProductCommit { get; set; } = null;

        /// <summary>
        /// Harness assembly version.
        /// </summary>
        public string? HarnessVersion { get; set; } = null;

        /// <summary>
        /// Last commit that changed the harness, its dataset, or its stack, with -dirty when any of them has changes.
        /// </summary>
        public string? HarnessCommit { get; set; } = null;

        /// <summary>
        /// Machine name, or (redacted).
        /// </summary>
        public string Machine { get; set; } = String.Empty;

        /// <summary>
        /// Operating system.
        /// </summary>
        public string Os { get; set; } = String.Empty;

        /// <summary>
        /// Processor.
        /// </summary>
        public string Cpu { get; set; } = String.Empty;

        /// <summary>
        /// Logical processors.
        /// </summary>
        public int Cores { get; set; } = 0;

        /// <summary>
        /// Harness .NET runtime.
        /// </summary>
        public string Runtime { get; set; } = String.Empty;

        /// <summary>
        /// Containers of the bench compose project and their images.
        /// </summary>
        public List<ImageDigest> Images { get; set; } = new List<ImageDigest>();

        /// <summary>
        /// Services outside the harness that the numbers depend on.
        /// </summary>
        public List<string> ExternalServices { get; set; } = new List<string>();

        /// <summary>
        /// Dataset name.
        /// </summary>
        public string? Dataset { get; set; } = null;

        /// <summary>
        /// SHA-256 of the dataset file.
        /// </summary>
        public string? DatasetSha256 { get; set; } = null;

        /// <summary>
        /// Complete command line.
        /// </summary>
        public string CommandLine { get; set; } = String.Empty;
    }
}

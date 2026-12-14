namespace Test.Relay.Benchmark.Datasets
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// A dataset in the neutral format of benchmarks/datasets/SCHEMA.md: corpora of devices (the items) and pushes with known
    /// outcomes (the probes). Each corpus is registered as its own Wink server (the workspace).
    /// </summary>
    public class RelayDataset
    {
        /// <summary>
        /// Dataset name, used in report file names.
        /// </summary>
        public string Name { get; set; } = String.Empty;

        /// <summary>
        /// What the dataset covers.
        /// </summary>
        public string Description { get; set; } = String.Empty;

        /// <summary>
        /// Corpora, run in order.
        /// </summary>
        public List<DatasetCorpus> Corpora { get; set; } = new List<DatasetCorpus>();
    }
}

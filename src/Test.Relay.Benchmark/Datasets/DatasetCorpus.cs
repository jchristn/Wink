namespace Test.Relay.Benchmark.Datasets
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// One household: a server's devices and the probes run as that server, in order.
    /// </summary>
    public class DatasetCorpus
    {
        /// <summary>
        /// Corpus identifier: lower case letters, digits, and dashes.
        /// </summary>
        public string Id { get; set; } = String.Empty;

        /// <summary>
        /// What the corpus covers.
        /// </summary>
        public string Description { get; set; } = String.Empty;

        /// <summary>
        /// Devices registered before any probe runs.
        /// </summary>
        public List<DatasetDevice> Devices { get; set; } = new List<DatasetDevice>();

        /// <summary>
        /// Probes, run in order, because some depend on earlier ones (a device marked gone stays gone).
        /// </summary>
        public List<DatasetProbe> Probes { get; set; } = new List<DatasetProbe>();
    }
}

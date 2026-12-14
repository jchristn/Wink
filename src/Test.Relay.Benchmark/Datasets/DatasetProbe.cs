namespace Test.Relay.Benchmark.Datasets
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// One push with a known correct outcome.
    /// </summary>
    public class DatasetProbe
    {
        /// <summary>
        /// Probe identifier, unique in the corpus.
        /// </summary>
        public string Id { get; set; } = String.Empty;

        /// <summary>
        /// What makes it hard, such as cross-server, gone-ticket, or bad-signature.
        /// </summary>
        public string Type { get; set; } = String.Empty;

        /// <summary>
        /// The area it tests, such as motion, isolation, provider, authentication, or validation.
        /// </summary>
        public string Category { get; set; } = String.Empty;

        /// <summary>
        /// Optional note.
        /// </summary>
        public string? Description { get; set; } = null;

        /// <summary>
        /// True when the correct outcome is that no push is accepted: a refusal, NotFound, Gone, or a provider error.
        /// </summary>
        public bool Negative { get; set; } = false;

        /// <summary>
        /// Device references: a device of this corpus, "corpus/device" for another corpus's device, or "unknown:name" for a
        /// device that was never registered.
        /// </summary>
        public List<string> Devices { get; set; } = new List<string>();

        /// <summary>
        /// Alert title.
        /// </summary>
        public string Title { get; set; } = String.Empty;

        /// <summary>
        /// Alert body, or null.
        /// </summary>
        public string? Body { get; set; } = null;

        /// <summary>
        /// Event type and camera. The harness adds a unique event ID per probe and run.
        /// </summary>
        public ProbeData Data { get; set; } = new ProbeData();

        /// <summary>
        /// Seconds Expo keeps trying.
        /// </summary>
        public int TimeToLiveSeconds { get; set; } = 600;

        /// <summary>
        /// How the request is spoiled: None, NoAuth, BadSignature, WrongSecret, UnknownAccessKey, StaleDate, ChangedBody,
        /// ReusedNonce, or TwoSchemes.
        /// </summary>
        public string Tamper { get; set; } = "None";

        /// <summary>
        /// A device of this corpus that must be inactive at the relay before the probe is sent (after a receipt), or null.
        /// </summary>
        public string? WaitForInactive { get; set; } = null;

        /// <summary>
        /// The oracle.
        /// </summary>
        public ProbeExpectation Expect { get; set; } = new ProbeExpectation();
    }
}

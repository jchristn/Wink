namespace Test.Relay.Benchmark.Reporting
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// A container of the bench stack and the image it ran.
    /// </summary>
    public class ImageDigest
    {
        /// <summary>
        /// Container name.
        /// </summary>
        public string Container { get; set; } = String.Empty;

        /// <summary>
        /// Image reference from the compose file.
        /// </summary>
        public string Image { get; set; } = String.Empty;

        /// <summary>
        /// Local image ID (sha256), which identifies a local build.
        /// </summary>
        public string ImageId { get; set; } = String.Empty;

        /// <summary>
        /// Registry digests, empty for an image built locally.
        /// </summary>
        public List<string> RepoDigests { get; set; } = new List<string>();

        /// <summary>
        /// When the image was built.
        /// </summary>
        public string? Created { get; set; } = null;
    }
}

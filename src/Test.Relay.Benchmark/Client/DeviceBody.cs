namespace Test.Relay.Benchmark.Client
{
    using System;

    /// <summary>
    /// A device as the relay returns it, without its token.
    /// </summary>
    public class DeviceBody
    {
        /// <summary>
        /// Device identifier.
        /// </summary>
        public string Id { get; set; } = String.Empty;

        /// <summary>
        /// Owning server.
        /// </summary>
        public string ServerId { get; set; } = String.Empty;

        /// <summary>
        /// Platform.
        /// </summary>
        public string Platform { get; set; } = String.Empty;

        /// <summary>
        /// False once the token is gone.
        /// </summary>
        public bool Active { get; set; } = true;

        /// <summary>
        /// Last provider failure, if any.
        /// </summary>
        public string? LastFailure { get; set; } = null;
    }
}

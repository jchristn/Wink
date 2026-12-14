namespace Test.Relay.Benchmark
{
    /// <summary>
    /// Exit codes shared by every benchmark suite in this family, so scripts and CI can depend on them.
    /// </summary>
    public static class ExitCodes
    {
        /// <summary>
        /// Success.
        /// </summary>
        public const int Success = 0;

        /// <summary>
        /// Error, failed check, validation failure, or regression found by compare.
        /// </summary>
        public const int Failure = 1;

        /// <summary>
        /// Unknown command or bad usage.
        /// </summary>
        public const int Usage = 2;

        /// <summary>
        /// Incomplete run: some input could not be set up, so the results are not comparable.
        /// </summary>
        public const int Incomplete = 3;

        /// <summary>
        /// Cancelled with Ctrl+C.
        /// </summary>
        public const int Cancelled = 130;
    }
}

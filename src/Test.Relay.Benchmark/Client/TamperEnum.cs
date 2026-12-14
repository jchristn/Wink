namespace Test.Relay.Benchmark.Client
{
    /// <summary>
    /// How a signed request is spoiled for a negative probe.
    /// </summary>
    public enum TamperEnum
    {
        /// <summary>
        /// A correctly signed request.
        /// </summary>
        None,

        /// <summary>
        /// No authentication headers at all.
        /// </summary>
        NoAuth,

        /// <summary>
        /// A random signature.
        /// </summary>
        BadSignature,

        /// <summary>
        /// Signed with a secret that is not the server's.
        /// </summary>
        WrongSecret,

        /// <summary>
        /// An access key that was never issued.
        /// </summary>
        UnknownAccessKey,

        /// <summary>
        /// x-date ten minutes in the past, signed correctly.
        /// </summary>
        StaleDate,

        /// <summary>
        /// One body signed, another sent.
        /// </summary>
        ChangedBody,

        /// <summary>
        /// A correct request, then the same request again with the same nonce. The probe judges the second.
        /// </summary>
        ReusedNonce,

        /// <summary>
        /// A correct signature plus an x-api-key header.
        /// </summary>
        TwoSchemes
    }
}

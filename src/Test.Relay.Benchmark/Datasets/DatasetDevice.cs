namespace Test.Relay.Benchmark.Datasets
{
    using System;

    /// <summary>
    /// A phone: its platform, its fictional Expo push token, and how the stub answers pushes to it.
    /// </summary>
    public class DatasetDevice
    {
        /// <summary>
        /// Device identifier within the corpus.
        /// </summary>
        public string Id { get; set; } = String.Empty;

        /// <summary>
        /// Ios or Android.
        /// </summary>
        public string Platform { get; set; } = "Ios";

        /// <summary>
        /// Expo push token, ExponentPushToken[...].
        /// </summary>
        public string Token { get; set; } = String.Empty;

        /// <summary>
        /// Ok, TicketGone, TicketRateLimited, TicketCredentials, or ReceiptGone. Must agree with the marker in the token.
        /// </summary>
        public string Behavior { get; set; } = "Ok";
    }
}

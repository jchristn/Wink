namespace Test.Relay.Benchmark.Runners
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Relay.Benchmark.Stub;

    /// <summary>
    /// The stub command: runs the Expo stub on its own until stopped. The bench stack runs it in a container.
    /// </summary>
    public static class StubRunner
    {
        /// <summary>
        /// Run the command.
        /// </summary>
        /// <param name="arguments">Command line.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Exit code.</returns>
        public static async Task<int> RunAsync(BenchmarkArguments arguments, CancellationToken token)
        {
            string listen = arguments.GetString("listen", "http://127.0.0.1:39901/");
            string expoToken = arguments.GetString("expo-token", Environment.GetEnvironmentVariable("WINK_RELAY_BENCH_EXPO_TOKEN") ?? BenchmarkContext.DefaultExpoToken);
            arguments.EnsureNoUnknown();
            using (ExpoStub stub = new ExpoStub(listen, expoToken))
            {
                Console.WriteLine("Expo stub listening on " + listen + " (send " + ExpoStub.SendPath + ", receipts " + ExpoStub.ReceiptsPath + ", control /stub/*)");
                try
                {
                    await stub.RunAsync(token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                }
            }

            Console.WriteLine("Expo stub stopped");
            return ExitCodes.Success;
        }
    }
}

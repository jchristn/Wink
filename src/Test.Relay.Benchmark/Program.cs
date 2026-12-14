namespace Test.Relay.Benchmark
{
    using System;
    using System.IO;
    using System.Net.Http;
    using System.Runtime.InteropServices;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Relay.Benchmark.Runners;

    /// <summary>
    /// Entry point of Wink.Relay.Benchmark: command dispatch and the shared exit codes.
    /// </summary>
    public static class Program
    {
        #region Private-Members

        private const string _Usage = @"Wink.Relay.Benchmark: benchmark of the Wink notification relay (see benchmarks/README.md)

Usage: Wink.Relay.Benchmark <command> [--option value] [--flag]

Commands:
  validate     Check a dataset file.                              [--dataset path]
  delivery     Delivery correctness: right device, exact payload, and every negative probe. The CI gate.
                                                                  [--dataset path] [--wait-timeout 45]
  load         Closed and open loop at fixed rates.               [--rates 10,50,200] [--modes closed,open]
                                                                  [--duration 20] [--warmup 5] [--devices 50] [--batch 1]
                                                                  [--workers 8] [--max-in-flight 2000] [--stub-delay-ms 0]
  resilience   Provider slow, past the timeout, down, failing, and rate limiting.
                                                                  [--scenarios slow,timeout,down,error,ratelimit] [--rate 10]
                                                                  [--fault-seconds 10] [--slow-ms 2000] [--hang-ms 12000]
  compare      Paired comparison of two reports of the same kind. Exit 1 on regression.
                                                                  --baseline a.json --candidate b.json [--name n]
                                                                  [--tolerance 0.01] [--alpha 0.05] [--latency-tolerance 0.2]
                                                                  [--allow-partial] [--strict true]
  history      Every round side by side.                          [--rounds R1=label,R2=label]
  stub         Run the deterministic Expo stub on its own.        [--listen http://127.0.0.1:39901/]

Shared options (delivery, load, resilience):
  --relay-url http://127.0.0.1:39900   --stub-url http://127.0.0.1:39901   --metrics-url http://127.0.0.1:39966/metrics
  --label name   --results-dir path   --redact-machine   --max-connections 512   --timeout-ms 30000

Exit codes: 0 success, 1 failure or regression, 2 bad usage, 3 incomplete run, 130 cancelled.";

        #endregion

        #region Public-Methods

        /// <summary>
        /// Entry point.
        /// </summary>
        /// <param name="args">Command line.</param>
        /// <returns>Exit code.</returns>
        public static async Task<int> Main(string[] args)
        {
            using (CancellationTokenSource cancel = new CancellationTokenSource())
            using (PosixSignalRegistration terminate = PosixSignalRegistration.Create(PosixSignal.SIGTERM, context =>
            {
                context.Cancel = true;
                cancel.Cancel();
            }))
            {
                Console.CancelKeyPress += (sender, e) =>
                {
                    e.Cancel = true;
                    cancel.Cancel();
                };

                try
                {
                    BenchmarkArguments arguments = new BenchmarkArguments(args);
                    switch (arguments.Command)
                    {
                        case "validate":
                            return await ValidateRunner.RunAsync(arguments, cancel.Token).ConfigureAwait(false);
                        case "delivery":
                            return await DeliveryRunner.RunAsync(arguments, cancel.Token).ConfigureAwait(false);
                        case "load":
                            return await LoadRunner.RunAsync(arguments, cancel.Token).ConfigureAwait(false);
                        case "resilience":
                            return await ResilienceRunner.RunAsync(arguments, cancel.Token).ConfigureAwait(false);
                        case "compare":
                            return await CompareRunner.RunAsync(arguments, cancel.Token).ConfigureAwait(false);
                        case "history":
                            return await HistoryRunner.RunAsync(arguments, cancel.Token).ConfigureAwait(false);
                        case "stub":
                            return await StubRunner.RunAsync(arguments, cancel.Token).ConfigureAwait(false);
                        case "help":
                            Console.WriteLine(_Usage);
                            return ExitCodes.Success;
                        default:
                            throw new UsageException(arguments.Command.Length == 0 ? "No command given." : "Unknown command '" + arguments.Command + "'.");
                    }
                }
                catch (UsageException ex)
                {
                    Console.Error.WriteLine(ex.Message);
                    Console.Error.WriteLine();
                    Console.Error.WriteLine(_Usage);
                    return ExitCodes.Usage;
                }
                catch (OperationCanceledException) when (cancel.IsCancellationRequested)
                {
                    Console.Error.WriteLine("Cancelled.");
                    return ExitCodes.Cancelled;
                }
                catch (Exception ex) when (ex is IOException || ex is HttpRequestException || ex is InvalidDataException || ex is UnauthorizedAccessException)
                {
                    Console.Error.WriteLine("error: " + ex.Message);
                    return ExitCodes.Failure;
                }
            }
        }

        #endregion
    }
}

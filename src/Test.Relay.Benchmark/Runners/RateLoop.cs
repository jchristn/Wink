namespace Test.Relay.Benchmark.Runners
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Drives requests at a target rate. The open loop sends on a fixed schedule whatever the answers do, and measures
    /// latency from the scheduled time, so a stall in the relay shows up in the percentiles. The closed loop has a fixed set
    /// of workers that each wait for an answer before the next send (paced to the same schedule), which finds the ceiling but
    /// hides stalls. Both stop scheduling at the deadline and let in-flight requests finish.
    /// </summary>
    public static class RateLoop
    {
        #region Public-Methods

        /// <summary>
        /// Open loop.
        /// </summary>
        /// <param name="rate">Requests per second.</param>
        /// <param name="seconds">Length of the schedule.</param>
        /// <param name="maxInFlight">Most requests in flight; a send past it is skipped and counted.</param>
        /// <param name="tag">Tag for every result.</param>
        /// <param name="send">Sends request i and fills in its status and outcome.</param>
        /// <param name="stop">Checked before each send; true stops scheduling early. Null for never.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Every scheduled request, in schedule order.</returns>
        public static async Task<List<OperationResult>> OpenAsync(int rate, double seconds, int maxInFlight, string tag, Func<int, OperationResult, Task> send, Func<bool>? stop, CancellationToken token)
        {
            int total = Math.Max(1, (int)Math.Round(rate * seconds));
            List<OperationResult> results = new List<OperationResult>(total);
            List<Task> running = new List<Task>(total);
            long start = Stopwatch.GetTimestamp();
            int inFlight = 0;
            for (int i = 0; i < total; i++)
            {
                if (stop != null && stop()) break;
                long scheduled = start + (long)(i * (double)Stopwatch.Frequency / rate);
                await WaitUntilAsync(scheduled, token).ConfigureAwait(false);
                OperationResult result = new OperationResult { Index = i, Tag = tag, ScheduledTicks = scheduled };
                results.Add(result);
                if (Volatile.Read(ref inFlight) >= maxInFlight)
                {
                    result.Skipped = true;
                    result.ErrorKind = "skipped (in-flight cap)";
                    result.StartTicks = result.EndTicks = Stopwatch.GetTimestamp();
                    continue;
                }

                Interlocked.Increment(ref inFlight);
                running.Add(RunOneAsync(result, send, () => Interlocked.Decrement(ref inFlight)));
            }

            await Task.WhenAll(running).ConfigureAwait(false);
            return results;
        }

        /// <summary>
        /// Closed loop, paced.
        /// </summary>
        /// <param name="rate">Requests per second the workers aim for.</param>
        /// <param name="seconds">Length of the schedule.</param>
        /// <param name="workers">Workers.</param>
        /// <param name="tag">Tag for every result.</param>
        /// <param name="send">Sends request i and fills in its status and outcome.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Every request sent, in schedule order.</returns>
        public static async Task<List<OperationResult>> ClosedAsync(int rate, double seconds, int workers, string tag, Func<int, OperationResult, Task> send, CancellationToken token)
        {
            int total = Math.Max(1, (int)Math.Round(rate * seconds));
            long start = Stopwatch.GetTimestamp();
            long deadline = start + (long)(seconds * Stopwatch.Frequency);
            ConcurrentBag<OperationResult> results = new ConcurrentBag<OperationResult>();
            int next = -1;
            List<Task> tasks = new List<Task>();
            for (int w = 0; w < workers; w++)
            {
                tasks.Add(Task.Run(async () =>
                {
                    while (true)
                    {
                        int i = Interlocked.Increment(ref next);
                        if (i >= total || Stopwatch.GetTimestamp() >= deadline) return;
                        long scheduled = start + (long)(i * (double)Stopwatch.Frequency / rate);
                        await WaitUntilAsync(scheduled, token).ConfigureAwait(false);
                        OperationResult result = new OperationResult { Index = i, Tag = tag, ScheduledTicks = scheduled };
                        results.Add(result);
                        await RunOneAsync(result, send, null).ConfigureAwait(false);
                    }
                }, token));
            }

            await Task.WhenAll(tasks).ConfigureAwait(false);
            return results.OrderBy(r => r.Index).ToList();
        }

        #endregion

        #region Private-Methods

        private static async Task RunOneAsync(OperationResult result, Func<int, OperationResult, Task> send, Action? done)
        {
            // Leave the scheduling loop at once; the request runs on the thread pool.
            await Task.Yield();
            try
            {
                result.StartTicks = Stopwatch.GetTimestamp();
                await send(result.Index, result).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                result.Success = false;
                result.ErrorKind = "harness: " + ex.GetType().Name;
            }
            finally
            {
                result.EndTicks = Stopwatch.GetTimestamp();
                done?.Invoke();
            }
        }

        private static async Task WaitUntilAsync(long target, CancellationToken token)
        {
            while (true)
            {
                token.ThrowIfCancellationRequested();
                long remaining = target - Stopwatch.GetTimestamp();
                if (remaining <= 0) return;
                double ms = remaining * 1000.0 / Stopwatch.Frequency;
                if (ms > 3) await Task.Delay(TimeSpan.FromMilliseconds(ms - 2), token).ConfigureAwait(false);
                else if (ms > 0.5) await Task.Yield();
                else Thread.SpinWait(50);
            }
        }

        #endregion
    }
}

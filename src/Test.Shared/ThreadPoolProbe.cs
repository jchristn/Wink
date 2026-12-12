namespace Test.Shared
{
    using System;
    using System.Diagnostics;
    using System.Threading;

    /// <summary>
    /// Measures how long work waits for a thread-pool thread while a test runs, to tell a starved thread pool from a slow
    /// computer. Every 200 ms it queues a work item and times how long it takes to start.
    /// </summary>
    public sealed class ThreadPoolProbe : IDisposable
    {
        #region Private-Members

        private readonly Thread _Thread;
        private volatile bool _Stopped = false;
        private long _WorstWaitMs = 0;
        private long _MostQueued = 0;
        private int _MostThreads = 0;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Start measuring.
        /// </summary>
        public ThreadPoolProbe()
        {
            _Thread = new Thread(Run) { IsBackground = true, Name = "ThreadPoolProbe" };
            _Thread.Start();
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// What was measured, in one line.
        /// </summary>
        /// <returns>Description.</returns>
        public string Describe()
        {
            int minWorkers;
            int minIo;
            ThreadPool.GetMinThreads(out minWorkers, out minIo);
            return "Thread pool: longest wait for a thread " + Interlocked.Read(ref _WorstWaitMs) + " ms, most work queued "
                + Interlocked.Read(ref _MostQueued) + ", most threads " + _MostThreads + ", minimum threads " + minWorkers
                + ", processors " + Environment.ProcessorCount + ".";
        }

        /// <summary>
        /// Stop measuring.
        /// </summary>
        public void Dispose()
        {
            _Stopped = true;
        }

        #endregion

        #region Private-Methods

        private void Run()
        {
            while (!_Stopped)
            {
                // Not disposed: after a timeout the queued item may still run and set it.
                ManualResetEventSlim started = new ManualResetEventSlim(false);
                Stopwatch watch = Stopwatch.StartNew();
                ThreadPool.UnsafeQueueUserWorkItem(_ => started.Set(), null);
                started.Wait(TimeSpan.FromSeconds(60));
                long waited = watch.ElapsedMilliseconds;
                if (waited > Interlocked.Read(ref _WorstWaitMs)) Interlocked.Exchange(ref _WorstWaitMs, waited);

                long queued = ThreadPool.PendingWorkItemCount;
                if (queued > Interlocked.Read(ref _MostQueued)) Interlocked.Exchange(ref _MostQueued, queued);
                _MostThreads = Math.Max(_MostThreads, ThreadPool.ThreadCount);
                Thread.Sleep(200);
            }
        }

        #endregion
    }
}

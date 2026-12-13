namespace Wink.Core.Media
{
    using System;
    using System.Threading;

    /// <summary>
    /// Keeps enough thread-pool threads for the output pipes of running processes. On Windows, .NET reads a child process's
    /// standard output and standard error by blocking a thread-pool thread for each pipe while the process runs. A few
    /// cameras hold more threads than the pool starts with, and the pool adds threads slowly, so everything else, the
    /// streams included, waited seconds for a thread. On other systems pipe reads do not block a thread, and this does
    /// nothing.
    /// Thread safety: safe for concurrent use.
    /// </summary>
    public static class PipeThreads
    {
        #region Private-Members

        private static readonly object _Lock = new object();
        private static int _Reserved = 0;
        private static int _BaselineWorkers = -1;
        private static int _BaselineIo = -1;

        #endregion

        #region Public-Methods

        /// <summary>
        /// Reserve threads for the pipes of a process that is starting.
        /// </summary>
        /// <param name="pipes">Pipes that will be read while the process runs.</param>
        public static void Reserve(int pipes)
        {
            if (!OperatingSystem.IsWindows() || pipes <= 0) return;
            lock (_Lock)
            {
                if (_BaselineWorkers < 0) ThreadPool.GetMinThreads(out _BaselineWorkers, out _BaselineIo);
                _Reserved += pipes;
                Apply();
            }
        }

        /// <summary>
        /// Return the threads of a process that has ended.
        /// </summary>
        /// <param name="pipes">The number given to <see cref="Reserve"/>.</param>
        public static void Release(int pipes)
        {
            if (!OperatingSystem.IsWindows() || pipes <= 0) return;
            lock (_Lock)
            {
                _Reserved = Math.Max(0, _Reserved - pipes);
                Apply();
            }
        }

        #endregion

        #region Private-Methods

        private static void Apply()
        {
            ThreadPool.SetMinThreads(_BaselineWorkers + _Reserved, _BaselineIo);
        }

        #endregion
    }
}

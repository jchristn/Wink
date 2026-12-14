namespace Test.Relay.Benchmark
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Runs a helper program (git, docker) with an argument list, never through a shell, and returns what it printed.
    /// </summary>
    public static class ProcessRunner
    {
        /// <summary>
        /// Run a program.
        /// </summary>
        /// <param name="fileName">Program.</param>
        /// <param name="arguments">Arguments, each passed as is.</param>
        /// <param name="workingDirectory">Working directory, or null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Standard output, trimmed, or null when the program failed or could not start.</returns>
        public static async Task<string?> RunAsync(string fileName, IEnumerable<string> arguments, string? workingDirectory, CancellationToken token)
        {
            ProcessStartInfo info = new ProcessStartInfo(fileName)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            foreach (string argument in arguments) info.ArgumentList.Add(argument);
            if (workingDirectory != null) info.WorkingDirectory = workingDirectory;
            try
            {
                using (Process? process = Process.Start(info))
                {
                    if (process == null) return null;
                    using (CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(token))
                    {
                        timeout.CancelAfter(TimeSpan.FromSeconds(20));
                        Task<string> output = process.StandardOutput.ReadToEndAsync(timeout.Token);
                        Task<string> error = process.StandardError.ReadToEndAsync(timeout.Token);
                        await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
                        string text = await output.ConfigureAwait(false);
                        await error.ConfigureAwait(false);
                        return process.ExitCode == 0 ? text.Trim() : null;
                    }
                }
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || ex is InvalidOperationException || (ex is OperationCanceledException && !token.IsCancellationRequested))
            {
                return null;
            }
        }
    }
}

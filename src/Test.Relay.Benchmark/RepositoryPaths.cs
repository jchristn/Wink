namespace Test.Relay.Benchmark
{
    using System;
    using System.IO;

    /// <summary>
    /// Finds the repository root: the nearest folder, walking up from the working directory or the executable, that holds
    /// both .git (a folder, or a file in a worktree) and benchmarks/. Default paths resolve from it, never from the working
    /// directory, so a run from src/ cannot leave files in a stray folder.
    /// </summary>
    public static class RepositoryPaths
    {
        #region Public-Methods

        /// <summary>
        /// The repository root, or null when none is found.
        /// </summary>
        /// <returns>Absolute path or null.</returns>
        public static string? FindRoot()
        {
            string? fromWorkingDirectory = WalkUp(Directory.GetCurrentDirectory());
            if (fromWorkingDirectory != null) return fromWorkingDirectory;
            return WalkUp(AppContext.BaseDirectory);
        }

        /// <summary>
        /// The repository root.
        /// </summary>
        /// <returns>Absolute path.</returns>
        /// <exception cref="UsageException">Thrown when no repository root is found.</exception>
        public static string RequireRoot()
        {
            string? root = FindRoot();
            if (root == null) throw new UsageException("Could not find the repository root (a folder with .git and benchmarks/). Run from inside the repository, or pass the paths explicitly.");
            return root;
        }

        #endregion

        #region Private-Methods

        private static string? WalkUp(string start)
        {
            DirectoryInfo? directory = new DirectoryInfo(Path.GetFullPath(start));
            while (directory != null)
            {
                string git = Path.Combine(directory.FullName, ".git");
                bool hasGit = Directory.Exists(git) || File.Exists(git);
                if (hasGit && Directory.Exists(Path.Combine(directory.FullName, "benchmarks"))) return directory.FullName;
                directory = directory.Parent;
            }

            return null;
        }

        #endregion
    }
}

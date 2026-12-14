namespace Wink.Relay.Sdk.Test
{
    using System.Threading.Tasks;
    using Touchstone.Cli;

    /// <summary>
    /// Runs the SDK cases against a relay in this process.
    /// </summary>
    internal static class Program
    {
        private static Task<int> Main(string[] args)
        {
            return ConsoleRunner.RunMainAsync(SdkSuites.All, args);
        }
    }
}

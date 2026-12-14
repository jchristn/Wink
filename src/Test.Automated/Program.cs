namespace Test.Automated
{
    using System.Collections.Generic;
    using System.Threading.Tasks;
    using Test.Shared;
    using Touchstone.Cli;
    using Touchstone.Core;

    internal static class Program
    {
        private static Task<int> Main(string[] args)
        {
            List<TestSuiteDescriptor> suites = new List<TestSuiteDescriptor>(WinkSuites.All);
            suites.AddRange(RelaySuites.All);
            return ConsoleRunner.RunMainAsync(suites, args);
        }
    }
}

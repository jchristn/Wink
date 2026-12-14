namespace Test.Shared
{
    using System.Collections.Generic;
    using Touchstone.Core;

    /// <summary>
    /// Every notification relay test suite, used by all test runners.
    /// </summary>
    public sealed class RelaySuites : ITestSuiteProvider
    {
        /// <summary>
        /// All suites, with new descriptors on each access.
        /// </summary>
        public static IReadOnlyList<TestSuiteDescriptor> All
        {
            get
            {
                return new List<TestSuiteDescriptor>
                {
                    RelayAuthSuite.Create(),
                    RelayDeviceSuite.Create(),
                    RelayPushSuite.Create(),
                    RelayOperationsSuite.Create()
                };
            }
        }

        /// <inheritdoc />
        public IReadOnlyList<TestSuiteDescriptor> Suites
        {
            get
            {
                return All;
            }
        }
    }
}
